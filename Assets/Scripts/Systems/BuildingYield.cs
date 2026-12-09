using System;
using System.Collections.Generic;
using NUnit.Framework.Constraints;
using UnityEngine;
using UnityEngine.Serialization;

namespace Evergreen.Systems
{
    /// <summary>
    /// Put this on any building. While active (and not expired) it counts toward the
    /// city's totals every tick. Values are per in-game year (negative = cost/upkeep).
    /// If a BuildingDefinition is assigned, its name, icon, yields and lifespan are used;
    /// otherwise the fallback fields below are used.
    /// Needs a Collider2D so BuildingClickSelector can find it when clicked.
    /// </summary>
    public class BuildingYield : MonoBehaviour, IYieldSource
    {
        /// <summary>Fires when any building reaches the end of its lifespan.</summary>
        public static event Action<BuildingYield> Expired;

        /// <summary>Months per year to assume if no SimulationClock can be found.</summary>
        const int FallbackTicksPerYear = 12;

        static readonly Color ExpiredTint = new Color(0.45f, 0.45f, 0.45f);

        [SerializeField] BuildingDefinition definition;

        [Header("Used when no definition is assigned")]
        [SerializeField] string displayName = "Building";

        [Tooltip("Per in-game year. Split evenly across the year's ticks. Negative = upkeep / damage.")]
        [SerializeField] ResourceYield yearlyYield;

        [Tooltip("Years before the building expires. 0 = never.")]
        [SerializeField, Min(0)] int lifespanYears;

        [Tooltip("Is this building currently producing? This shouldn't be touched unless something changes the behavior of BuildingYield (e.g RequireAdjacency)")]
        public bool producing = true;

        [SerializeField] HappinessRating happinessRating = HappinessRating.HappyLittle;

        [Tooltip("Used when no definition is assigned. Untick for roads and other pieces that should never spawn happiness pop-ups.")]
        [SerializeField] bool producesHappiness = true;

        [Tooltip("Optional. This sprite turns grey when the building expires.")]
        [FormerlySerializedAs("tintOnExpire")]
        [SerializeField] SpriteRenderer spriteToGreyOutOnExpire;

        [Tooltip("List of all GridCells this building takes up.")]
        [SerializeField] public List<GridCell> footprint = new List<GridCell>();

        [Header("Upgrades")]
        [Tooltip("Upgrades bought for this building. Filled at runtime by the upgrade panel.")]
        [SerializeField] List<BuildingUpgrade> installedUpgrades = new List<BuildingUpgrade>();

        public List<AlertInfo> statusAlerts = new List<AlertInfo>();

        /// <summary>Fires on this building whenever an upgrade is installed.</summary>
        public event Action<BuildingYield> UpgradesChanged;

        static readonly List<BuildingUpgrade> NoUpgrades = new List<BuildingUpgrade>();

        // Closed buildings (the starting city) produce nothing until this upgrade is bought.
        BuildingUpgrade activationUpgrade;
        readonly List<BuildingUpgrade> activationOnly = new List<BuildingUpgrade>(1);

        SimulationClock clock;

        // Ticks left during which this building produces nothing (Wild Card: Flooding).
        int suppressedTicks;

        // ---------- Read-only info (definition wins over the fallback fields) ----------

        public BuildingDefinition Definition => definition;
        public string DisplayName => (definition != null ? definition.displayName : displayName) + (IsDormant ? " (Closed)" : "");
        public Sprite Icon => definition != null ? definition.icon : null;
        public int LifespanYears => definition != null ? definition.lifespanYears : lifespanYears;

        /// <summary>Base rating plus every installed upgrade's steps, kept within Vomit-Love.</summary>
        public HappinessRating HappinessRating
        {
            get
            {
                int value = (int)(definition != null ? definition.happinessRating : happinessRating);
                foreach (BuildingUpgrade upgrade in installedUpgrades)
                    if (upgrade != null) value += upgrade.happinessRatingChange;
                return HappinessRatings.Clamp(value);
            }
        }

        /// <summary>How many ticks this building has existed for.</summary>
        public int AgeTicks { get; private set; }

        /// <summary>
        /// True while the building is closed (the starting city): no yields, no happiness pop-ups, and
        /// the only upgrade it offers is the one that reopens it.
        /// </summary>
        public bool IsDormant { get; private set; }

        /// <summary>The upgrade that reopens this building, or null if it isn't closed.</summary>
        public BuildingUpgrade ActivationUpgrade => IsDormant ? activationUpgrade : null;

        /// <summary>False for roads, closed buildings, expired or non-producing ones: they never spawn happiness pop-ups.</summary>
        public bool ProducesHappiness
        {
            get
            {
                if (IsDormant || IsExpired || !producing) return false;
                return definition != null ? definition.producesHappiness : producesHappiness;
            }
        }

        /// <summary>Closes the building until the given upgrade is bought. Used by the starting city.</summary>
        public void MakeDormant(BuildingUpgrade reopenUpgrade)
        {
            if (reopenUpgrade == null) return;
            activationUpgrade = reopenUpgrade;
            activationOnly.Clear();
            activationOnly.Add(reopenUpgrade);
            IsDormant = true;
            UpgradesChanged?.Invoke(this);
        }

        /// <summary>True once the lifespan has run out. Expired buildings yield nothing.</summary>
        public bool IsExpired { get; private set; }

        /// <summary>True while a temporary shutdown (e.g. the Flooding wild card) stops this building producing.</summary>
        public bool IsSuppressed => suppressedTicks > 0;

        /// <summary>Ticks left in the current shutdown, 0 if none.</summary>
        public int SuppressedTicksRemaining => suppressedTicks;

        /// <summary>Stops this building producing for this many ticks. Doesn't shorten a longer shutdown already running.</summary>
        public void Suppress(int ticks) => suppressedTicks = Mathf.Max(suppressedTicks, ticks);

        /// <summary>Yield before upgrades (ignores expiry).</summary>
        public ResourceYield BaseYearlyYield => definition != null ? definition.yearlyYield : yearlyYield;

        /// <summary>Total yearly change from every installed upgrade.</summary>
        public ResourceYield UpgradeBonus
        {
            get
            {
                ResourceYield total = ResourceYield.Zero;
                foreach (BuildingUpgrade upgrade in installedUpgrades)
                    if (upgrade != null) total += upgrade.yearlyChange;
                return total;
            }
        }

        /// <summary>What the building actually yields each year: base + upgrades, or nothing once expired.</summary>
        public ResourceYield YearlyYield
        {
            get
            {
                if (IsExpired || IsSuppressed || IsDormant) return ResourceYield.Zero;
                return producing? (BaseYearlyYield + UpgradeBonus) * YieldMultipliers : ResourceYield.Zero;
            }
            // Setting a custom yield detaches the definition so the custom value is actually used.
            set
            {
                definition = null;
                yearlyYield = value;
            }
        }

        /// <summary>Multiplicative bonuses that this building might recieve (e.g building yield cut in half from CutPerformanceInRadius).</summary>
        public ResourceYield YieldMultipliers = new ResourceYield(1, 1, 1, 1);

        /// <summary>The total amount of resources this building has produced in its lifetime.</summary>
        public ResourceYield TotalYield;

        /// <summary>Remaining lifespan in years (fractional). Infinity if it never expires.</summary>
        public float YearsRemaining
        {
            get
            {
                if (LifespanYears <= 0) return float.PositiveInfinity;

                int ticksPerYear = clock != null ? clock.TicksPerYear : FallbackTicksPerYear;
                float yearsLived = AgeTicks / (float)ticksPerYear;
                return Mathf.Max(0f, LifespanYears - yearsLived);
            }
        }

        /// <summary>Call from the placement system right after spawning.</summary>
        public void ApplyDefinition(BuildingDefinition newDefinition)
        {
            definition = newDefinition;
            AgeTicks = 0;
            IsExpired = false;
            IsDormant = false;
            installedUpgrades.Clear();
        }

        // ---------- Upgrades ----------

        /// <summary>Upgrades this building type can buy (from its definition), in display order. While closed, only the reopen upgrade.</summary>
        public IReadOnlyList<BuildingUpgrade> AvailableUpgrades =>
            IsDormant ? activationOnly
            : definition != null && definition.upgrades != null ? definition.upgrades : NoUpgrades;

        public IReadOnlyList<BuildingUpgrade> InstalledUpgrades => installedUpgrades;

        public bool HasUpgrade(BuildingUpgrade upgrade) => upgrade != null && installedUpgrades.Contains(upgrade);

        /// <summary>True if this building offers the upgrade, doesn't have it yet, and hasn't expired.</summary>
        public bool CanInstall(BuildingUpgrade upgrade)
        {
            if (upgrade == null || IsExpired || HasUpgrade(upgrade)) return false;
            foreach (BuildingUpgrade offered in AvailableUpgrades)
                if (offered == upgrade) return true;
            return false;
        }

        /// <summary>Spends the upgrade's cost and installs it. Returns false (and spends nothing) if it can't.</summary>
        public bool TryInstall(BuildingUpgrade upgrade, ResourceManager resources)
        {
            if (!CanInstall(upgrade)) return false;
            if (resources != null && !resources.TrySpend(WildCardManager.UpgradeCost(upgrade))) return false;

            if (IsDormant && upgrade == activationUpgrade)
            {
                // Reopening isn't kept as an installed upgrade, so storms can't "un-reopen" a building.
                IsDormant = false;
                WildCardManager.NotifyUpgradeInstalled();
                UpgradesChanged?.Invoke(this);
                return true;
            }

            installedUpgrades.Add(upgrade);
            WildCardManager.NotifyUpgradeInstalled();
            UpgradesChanged?.Invoke(this);
            return true;
        }

        /// <summary>Removes the most recently installed upgrade (no refund) and returns it, or null if there were none. Used by damage wild cards.</summary>
        public BuildingUpgrade RemoveLastUpgrade()
        {
            if (installedUpgrades.Count == 0) return null;
            BuildingUpgrade removed = installedUpgrades[installedUpgrades.Count - 1];
            installedUpgrades.RemoveAt(installedUpgrades.Count - 1);
            UpgradesChanged?.Invoke(this);
            return removed;
        }

        // ---------- Unity lifecycle ----------

        void OnEnable()
        {
            if (!IsExpired) ResourceManager.Register(this);
        }

        void OnDisable() => ResourceManager.Unregister(this);

        void Start()
        {
            clock = SimulationClock.Instance != null
                ? SimulationClock.Instance
                : FindFirstObjectByType<SimulationClock>();

            if (clock != null) clock.Ticked += OnTick;
        }

        void OnDestroy()
        {
            if (clock != null) clock.Ticked -= OnTick;
        }

        // ---------- Aging ----------

        void OnTick(SimulationClock tickingClock)
        {
            if (suppressedTicks > 0 && isActiveAndEnabled) suppressedTicks--;

            bool livesForever = LifespanYears <= 0;
            if (IsExpired || !isActiveAndEnabled || livesForever)
                return;

            AgeTicks++;
            int lifespanTicks = LifespanYears * tickingClock.TicksPerYear;
            if (AgeTicks >= lifespanTicks)
                Expire();
        }

        void Expire()
        {
            IsExpired = true;
            ResourceManager.Unregister(this);
            if (spriteToGreyOutOnExpire != null) spriteToGreyOutOnExpire.color = ExpiredTint;
            Expired?.Invoke(this);
        }
    }
}
