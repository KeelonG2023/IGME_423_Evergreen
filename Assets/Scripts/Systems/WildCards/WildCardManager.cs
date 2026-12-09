using System;
using System.Collections.Generic;
using UnityEngine;

namespace Evergreen.Systems
{
    /// <summary>What happened when a card resolved. Handy for a results pop-up later.</summary>
    public readonly struct WildCardOutcome
    {
        public readonly WildCard card;

        /// <summary>The building the card hit, if any. May already be destroyed (check with == null).</summary>
        public readonly BuildingYield target;

        /// <summary>False if the card fizzled (e.g. no buildings to damage, no upgrade available).</summary>
        public readonly bool hadEffect;

        /// <summary>One line describing the result, e.g. "Coal Plant lost Scrubbers."</summary>
        public readonly string summary;

        public WildCardOutcome(WildCard card, BuildingYield target, bool hadEffect, string summary)
        {
            this.card = card;
            this.target = target;
            this.hadEffect = hadEffect;
            this.summary = summary;
        }
    }

    /// <summary>One lasting Wild Card effect, for the HUD's "active effects" list.</summary>
    public readonly struct WildCardEffect
    {
        public readonly WildCard card;
        public readonly string text;

        public WildCardEffect(WildCard card, string text)
        {
            this.card = card;
            this.text = text;
        }
    }

    /// <summary>
    /// Shuffles, draws and resolves Wild Cards, and keeps the lasting effects they leave behind
    /// (temporary yields, next-upgrade discount, next-building discount, "must upgrade next").
    ///
    /// WildCardScreen (on the same object) draws a card when the audit card is closed and shows it. To use it by hand:
    ///   - Put this on any object in the scene (e.g. the Simulation prefab) and assign a deck.
    ///   - Call Draw() after an audit, or tick autoDraw to draw after the listed years.
    ///   - Cards that need a building (storm, flood, accident) wait in Pending until ResolvePending(building)
    ///     or ResolvePendingRandom() is called, unless targetMode is Random.
    ///   - Listen to CardDrawn / PendingTargetRequired / CardResolved to drive a pop-up.
    /// Placement and upgrade code ask the static helpers (BuildCost, UpgradeCost, ConstructionBlocked),
    /// which return normal values when there is no manager in the scene.
    /// </summary>
    [DefaultExecutionOrder(-80)] // After ResourceManager (-90).
    public class WildCardManager : MonoBehaviour, IYieldSource
    {
        public enum TargetMode
        {
            /// <summary>The card waits in Pending until the player picks a building.</summary>
            PlayerChoice,

            /// <summary>A random building is picked straight away.</summary>
            Random
        }

        public static WildCardManager Instance { get; private set; }

        /// <summary>The card drawn last, while it's pending or just resolved. Null before the first draw.</summary>
        public WildCard LastDrawn { get; private set; }

        [Header("References (found automatically if left empty)")]
        [SerializeField] SimulationClock clock;
        [SerializeField] ResourceManager resources;

        [Header("Deck")]
        [SerializeField] WildCardDeck deck;
        [Tooltip("0 = different shuffle every game. Any other value gives the same order every time (for testing).")]
        [SerializeField] int shuffleSeed;

        [Header("Drawing")]
        [Tooltip("Off by default: nothing draws until Draw() is called.")]
        [SerializeField] bool autoDraw;
        [Tooltip("Years elapsed after which to draw one card. 4/9/14 = right after the audits in years 5, 10 and 15.")]
        [SerializeField] List<int> drawAfterYears = new List<int> { 4, 9, 14 };
        [SerializeField] TargetMode targetMode = TargetMode.PlayerChoice;

        // ---------- Events ----------

        /// <summary>A card was drawn (before it resolves).</summary>
        public event Action<WildCard> CardDrawn;

        /// <summary>A drawn card needs a building. Call ResolvePending(building) or ResolvePendingRandom().</summary>
        public event Action<WildCard> PendingTargetRequired;

        /// <summary>A card finished resolving and went to the discard pile.</summary>
        public event Action<WildCardOutcome> CardResolved;

        /// <summary>A lasting effect started, was used up, or ran out.</summary>
        public event Action<WildCardManager> ModifiersChanged;

        // ---------- State ----------

        readonly List<WildCard> drawPile = new List<WildCard>();
        readonly List<WildCard> discardPile = new List<WildCard>();

        struct TemporaryYield
        {
            public WildCard source;
            public ResourceYield yearly;
            public int ticksLeft;
        }
        readonly List<TemporaryYield> temporaryYields = new List<TemporaryYield>();

        System.Random rng;
        int mustUpgradeTicksLeft;

        /// <summary>Card waiting for a building target, or null.</summary>
        public WildCard Pending { get; private set; }

        public IReadOnlyList<WildCard> DrawPile => drawPile;
        public IReadOnlyList<WildCard> DiscardPile => discardPile;

        /// <summary>Money off the next upgrade (Green Subsidy). 0 = none.</summary>
        public float NextUpgradeDiscount { get; private set; }

        /// <summary>Price multiplier for the next building (Construction Boom). 1 = none.</summary>
        public float NextBuildCostMultiplier { get; private set; } = 1f;

        /// <summary>True while Public Pressure blocks new buildings until an upgrade is bought.</summary>
        public bool MustUpgradeNext => mustUpgradeTicksLeft > 0;

        /// <summary>Sum of all temporary yearly changes still running (Heat Wave, New Investment).</summary>
        public ResourceYield YearlyYield
        {
            get
            {
                ResourceYield total = ResourceYield.Zero;
                foreach (TemporaryYield t in temporaryYields) total += t.yearly;
                return total;
            }
        }

        int TicksPerYear => clock != null ? clock.TicksPerYear : 12;
        int YearsToTicks(float years) => Mathf.Max(1, Mathf.RoundToInt(years * TicksPerYear));

        /// <summary>Every lasting effect still running, with a short line for each (e.g. "Next building half price").</summary>
        public List<WildCardEffect> ActiveEffects()
        {
            var list = new List<WildCardEffect>();
            if (NextBuildCostMultiplier < 1f)
                list.Add(new WildCardEffect(FindCard(WildCardSpecial.BuildCostMultiplier), $"Next building {NextBuildCostMultiplier:P0} of price"));
            if (NextUpgradeDiscount > 0f)
                list.Add(new WildCardEffect(FindCard(WildCardSpecial.UpgradeDiscount), $"Next upgrade ${NextUpgradeDiscount:N0} off"));
            if (MustUpgradeNext)
                list.Add(new WildCardEffect(FindCard(WildCardSpecial.RequireUpgradeNext), $"Buy an upgrade to build again ({FormatTicks(mustUpgradeTicksLeft)})"));
            foreach (TemporaryYield t in temporaryYields)
                list.Add(new WildCardEffect(t.source, $"{Describe(t.yearly)} / yr ({FormatTicks(t.ticksLeft)})"));
            return list;
        }

        WildCard FindCard(WildCardSpecial special)
        {
            if (LastDrawn != null && LastDrawn.special == special) return LastDrawn;
            for (int i = discardPile.Count - 1; i >= 0; i--)
                if (discardPile[i] != null && discardPile[i].special == special) return discardPile[i];
            return null;
        }

        string FormatTicks(int ticks)
        {
            float years = ticks / (float)Mathf.Max(1, TicksPerYear);
            if (years >= 1f) return FormatYears(Mathf.Ceil(years * 2f) / 2f) + " left";
            int months = Mathf.Max(1, Mathf.CeilToInt(years * 12f));
            return months == 1 ? "1 month left" : $"{months} months left";
        }

        // ---------- Static helpers for other systems (safe with no manager in the scene) ----------

        /// <summary>What placing this building costs right now (Construction Boom discount applied).</summary>
        public static float BuildCost(BuildingDefinition building)
        {
            if (building == null) return 0f;
            if (Instance == null) return building.cost;
            return Mathf.Round(building.cost * Instance.NextBuildCostMultiplier);
        }

        /// <summary>What installing this upgrade costs right now (Green Subsidy discount applied).</summary>
        public static float UpgradeCost(BuildingUpgrade upgrade)
        {
            if (upgrade == null) return 0f;
            if (Instance == null) return upgrade.cost;
            return Mathf.Max(0f, upgrade.cost - Instance.NextUpgradeDiscount);
        }

        /// <summary>True while Public Pressure forbids new buildings.</summary>
        public static bool ConstructionBlocked => Instance != null && Instance.MustUpgradeNext;

        /// <summary>Call after a building is bought. Uses up Construction Boom.</summary>
        public static void NotifyBuildingPlaced()
        {
            if (Instance == null || Mathf.Approximately(Instance.NextBuildCostMultiplier, 1f)) return;
            Instance.NextBuildCostMultiplier = 1f;
            Instance.ModifiersChanged?.Invoke(Instance);
        }

        /// <summary>Call after an upgrade is bought. Uses up Green Subsidy and clears Public Pressure.</summary>
        public static void NotifyUpgradeInstalled()
        {
            if (Instance == null) return;
            bool changed = Instance.NextUpgradeDiscount > 0f || Instance.MustUpgradeNext;
            Instance.NextUpgradeDiscount = 0f;
            Instance.mustUpgradeTicksLeft = 0;
            if (changed) Instance.ModifiersChanged?.Invoke(Instance);
        }

        // ---------- Unity lifecycle ----------

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning($"Second WildCardManager on '{name}' ignored. Only one is allowed.", this);
                Destroy(this);
                return;
            }
            Instance = this;

            if (clock == null) clock = SimulationClock.Instance != null ? SimulationClock.Instance : FindFirstObjectByType<SimulationClock>();
            if (resources == null) resources = ResourceManager.Instance != null ? ResourceManager.Instance : FindFirstObjectByType<ResourceManager>();

            rng = shuffleSeed != 0 ? new System.Random(shuffleSeed) : new System.Random();
            ResetDeck();
        }

        void OnEnable()
        {
            ResourceManager.Register(this);
            if (clock != null)
            {
                clock.Ticked += OnTick;
                clock.YearCompleted += OnYearCompleted;
            }
        }

        void OnDisable()
        {
            ResourceManager.Unregister(this);
            if (clock != null)
            {
                clock.Ticked -= OnTick;
                clock.YearCompleted -= OnYearCompleted;
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnTick(SimulationClock _)
        {
            bool changed = false;

            for (int i = temporaryYields.Count - 1; i >= 0; i--)
            {
                TemporaryYield t = temporaryYields[i];
                t.ticksLeft--;
                if (t.ticksLeft <= 0) { temporaryYields.RemoveAt(i); changed = true; }
                else temporaryYields[i] = t;
            }

            if (mustUpgradeTicksLeft > 0)
            {
                mustUpgradeTicksLeft--;
                if (mustUpgradeTicksLeft == 0) changed = true;
            }

            if (changed) ModifiersChanged?.Invoke(this);
        }

        void OnYearCompleted(int yearsElapsed)
        {
            if (autoDraw && drawAfterYears.Contains(yearsElapsed)) Draw();
        }

        // ---------- Deck ----------

        /// <summary>Puts every card back and shuffles. Also clears the pending card.</summary>
        public void ResetDeck()
        {
            drawPile.Clear();
            discardPile.Clear();
            Pending = null;
            LastDrawn = null;
            if (deck != null)
                foreach (WildCard card in deck.cards)
                    if (card != null) drawPile.Add(card);
            Shuffle(drawPile);
        }

        void Shuffle(List<WildCard> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        /// <summary>
        /// Draws the top card and resolves it (or parks it in Pending if it needs a building).
        /// Shuffles the discard pile back in when the draw pile runs out.
        /// Returns the card, or null if nothing could be drawn.
        /// </summary>
        public WildCard Draw()
        {
            if (resources != null && resources.IsGameOver) return null;
            if (Pending != null)
            {
                Debug.LogWarning($"WildCardManager: '{Pending.displayName}' is still waiting for a target. Resolve it before drawing again.", this);
                return null;
            }

            if (drawPile.Count == 0)
            {
                drawPile.AddRange(discardPile);
                discardPile.Clear();
                Shuffle(drawPile);
            }
            if (drawPile.Count == 0)
            {
                Debug.LogWarning("WildCardManager: the deck is empty.", this);
                return null;
            }

            WildCard card = drawPile[drawPile.Count - 1];
            drawPile.RemoveAt(drawPile.Count - 1);
            LastDrawn = card;
            CardDrawn?.Invoke(card);

            if (!card.NeedsBuildingTarget)
            {
                Finish(Apply(card, null));
                return card;
            }

            List<BuildingYield> targets = ValidTargets();
            if (targets.Count == 0)
            {
                Finish(new WildCardOutcome(card, null, false, "No buildings to affect."));
            }
            else if (targetMode == TargetMode.Random)
            {
                Finish(Apply(card, targets[rng.Next(targets.Count)]));
            }
            else
            {
                Pending = card;
                PendingTargetRequired?.Invoke(card);
            }
            return card;
        }

        /// <summary>Buildings a card can target: placed and not expired.</summary>
        public List<BuildingYield> ValidTargets()
        {
            var list = new List<BuildingYield>();
            foreach (BuildingYield b in FindObjectsByType<BuildingYield>(FindObjectsSortMode.None))
                if (b != null && b.isActiveAndEnabled && !b.IsExpired) list.Add(b);
            return list;
        }

        /// <summary>Resolves the pending card on the chosen building. Returns false if there's no pending card or the target is invalid.</summary>
        public bool ResolvePending(BuildingYield target)
        {
            if (Pending == null || target == null || !target.isActiveAndEnabled || target.IsExpired) return false;
            WildCard card = Pending;
            Pending = null;
            Finish(Apply(card, target));
            return true;
        }

        /// <summary>Resolves the pending card on a random building (e.g. if the player's pick times out).</summary>
        public void ResolvePendingRandom()
        {
            if (Pending == null) return;
            List<BuildingYield> targets = ValidTargets();
            if (targets.Count == 0)
            {
                WildCard card = Pending;
                Pending = null;
                Finish(new WildCardOutcome(card, null, false, "No buildings to affect."));
                return;
            }
            ResolvePending(targets[rng.Next(targets.Count)]);
        }

        void Finish(WildCardOutcome outcome)
        {
            discardPile.Add(outcome.card);
            CardResolved?.Invoke(outcome);
        }

        // ---------- Effects ----------

        WildCardOutcome Apply(WildCard card, BuildingYield target)
        {
            var notes = new List<string>();
            bool hadEffect = false;

            switch (card.special)
            {
                case WildCardSpecial.DamageBuilding:
                {
                    string buildingName = target.DisplayName;
                    BuildingUpgrade lost = target.RemoveLastUpgrade();
                    if (lost != null)
                    {
                        notes.Add($"{buildingName} lost {lost.displayName}.");
                    }
                    else
                    {
                        BuildingDemolition.Demolish(target, resources, 0f);
                        notes.Add($"{buildingName} was destroyed.");
                    }
                    hadEffect = true;
                    break;
                }

                case WildCardSpecial.ShutDownBuilding:
                    target.Suppress(YearsToTicks(card.specialYears));
                    notes.Add($"{target.DisplayName} stops producing for {FormatYears(card.specialYears)}.");
                    hadEffect = true;
                    break;

                case WildCardSpecial.UpgradeDiscount:
                    NextUpgradeDiscount += Mathf.Max(0f, card.specialAmount);
                    notes.Add($"Next upgrade costs ${card.specialAmount:N0} less.");
                    hadEffect = true;
                    ModifiersChanged?.Invoke(this);
                    break;

                case WildCardSpecial.BuildCostMultiplier:
                    NextBuildCostMultiplier = Mathf.Min(NextBuildCostMultiplier, Mathf.Max(0f, card.specialAmount));
                    notes.Add($"Next building costs {NextBuildCostMultiplier:P0} of its price.");
                    hadEffect = true;
                    ModifiersChanged?.Invoke(this);
                    break;

                case WildCardSpecial.RequireUpgradeNext:
                    if (AnyUpgradeAvailable())
                    {
                        mustUpgradeTicksLeft = Mathf.Max(mustUpgradeTicksLeft, YearsToTicks(card.specialYears));
                        notes.Add($"No new buildings until you buy an upgrade (up to {FormatYears(card.specialYears)}).");
                        hadEffect = true;
                        ModifiersChanged?.Invoke(this);
                    }
                    else
                    {
                        notes.Add("No upgrades available, so nothing happens.");
                    }
                    break;

                case WildCardSpecial.EnvironmentalReview:
                {
                    int green = CountGreenBuildings();
                    bool passed = green >= card.reviewThreshold;
                    ResourceYield change = passed ? card.instantChange : card.reviewFailChange;
                    notes.Add(passed
                        ? $"Passed ({green} green buildings): {Describe(change)}."
                        : $"Failed ({green}/{card.reviewThreshold} green buildings): {Describe(change)}.");
                    if (resources != null) resources.AddResources(change);
                    return new WildCardOutcome(card, null, true, string.Join(" ", notes)); // Review uses its own change, skip the shared ones.
                }
            }

            if (!IsZero(card.temporaryYearlyChange) && card.temporaryYears > 0f)
            {
                temporaryYields.Add(new TemporaryYield
                {
                    source = card,
                    yearly = card.temporaryYearlyChange,
                    ticksLeft = YearsToTicks(card.temporaryYears)
                });
                notes.Add($"{Describe(card.temporaryYearlyChange)} per year for {FormatYears(card.temporaryYears)}.");
                hadEffect = true;
                ModifiersChanged?.Invoke(this);
            }

            if (!IsZero(card.instantChange))
            {
                notes.Add($"{Describe(card.instantChange)}.");
                hadEffect = true;
                if (resources != null) resources.AddResources(card.instantChange); // Can trigger game over (e.g. Drought when broke).
            }

            if (notes.Count == 0) notes.Add("Nothing happens.");
            return new WildCardOutcome(card, target, hadEffect, string.Join(" ", notes));
        }

        /// <summary>True if any placed building can legally install any upgrade (offered, not owned, researched).</summary>
        bool AnyUpgradeAvailable()
        {
            foreach (BuildingYield b in ValidTargets())
                foreach (BuildingUpgrade u in b.AvailableUpgrades)
                    if (b.CanInstall(u) && ResearchUnlocks.IsAvailable(u)) return true;
            return false;
        }

        /// <summary>Buildings currently producing a positive eco yield. Stand-in for the board game's "Level 3 or 4".</summary>
        int CountGreenBuildings()
        {
            int count = 0;
            foreach (BuildingYield b in ValidTargets())
                if (b.YearlyYield.eco > 0f) count++;
            return count;
        }

        // ---------- Text helpers ----------

        static bool IsZero(ResourceYield y) =>
            Mathf.Approximately(y.money, 0f) && Mathf.Approximately(y.eco, 0f) &&
            Mathf.Approximately(y.population, 0f) && Mathf.Approximately(y.happiness, 0f);

        static string FormatYears(float years) =>
            Mathf.Approximately(years, 1f) ? "1 year" : $"{years:0.#} years";

        static string Signed(float v) => v >= 0f ? $"+{v:0.#}" : $"{v:0.#}";

        public static string Describe(ResourceYield y)
        {
            var parts = new List<string>();
            if (!Mathf.Approximately(y.money, 0f)) parts.Add(y.money >= 0f ? $"+${y.money:N0}" : $"-${-y.money:N0}");
            if (!Mathf.Approximately(y.eco, 0f)) parts.Add($"{Signed(y.eco)} eco");
            if (!Mathf.Approximately(y.population, 0f)) parts.Add($"{Signed(y.population)} population");
            if (!Mathf.Approximately(y.happiness, 0f)) parts.Add($"{Signed(y.happiness)} happiness");
            return parts.Count > 0 ? string.Join(", ", parts) : "no change";
        }
    }
}
