using System;
using System.Collections.Generic;
using UnityEngine;

namespace Evergreen.Systems
{
    /// <summary>
    /// Owns money, eco score, population and happiness. Every clock tick it adds up the yields of
    /// every registered IYieldSource and applies them. If money or population
    /// reaches zero, it halts the clock and raises GameOver. Eco can go negative; audits check it.
    /// </summary>
    [DefaultExecutionOrder(-90)] // After the clock, before buildings and UI.
    public class ResourceManager : MonoBehaviour
    {
        public static ResourceManager Instance { get; private set; }

        // ---------- Yield source registry ----------

        // Static so buildings can register even if they enable before the manager exists.
        static readonly List<IYieldSource> registeredSources = new List<IYieldSource>();
        public static IReadOnlyList<IYieldSource> Sources => registeredSources;

        public static void Register(IYieldSource source)
        {
            if (source != null && !registeredSources.Contains(source))
                registeredSources.Add(source);
        }

        public static void Unregister(IYieldSource source) => registeredSources.Remove(source);

        // Clear between play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => registeredSources.Clear();

        // ---------- Inspector ----------

        [SerializeField] SimulationClock clock;

        [Header("Starting values")]
        [SerializeField] float startingMoney = 1000f;
        [SerializeField] float startingEco = 0f;
        [SerializeField] float startingPopulation = 100f;
        [Tooltip("Happiness points at the start. Points are earned (pop-ups, buildings) and spent on research.")]
        [SerializeField, Min(0f)] float startingHappiness = 0f;

        // ---------- Current values ----------

        public float Money { get; private set; }
        public float Eco { get; private set; }
        public float Population { get; private set; }

        /// <summary>Happiness points. Starts at 0, never goes below 0, no upper limit. Not a fail state.</summary>
        public float Happiness { get; private set; }

        public ResourceYield Current => new ResourceYield(Money, Eco, Population, Happiness);

        /// <summary>What the most recent tick added (yearly net / ticks per year).</summary>
        public ResourceYield LastTickDelta { get; private set; }

        public bool IsGameOver { get; private set; }
        public GameOverReason GameOverReason { get; private set; }

        // ---------- Events ----------

        /// <summary>Fires whenever any resource value changes.</summary>
        public event Action<ResourceManager> ResourcesChanged;

        /// <summary>Fires once, when money, eco or population hits zero.</summary>
        public event Action<GameOverReason> GameOver;

        // ---------- Unity lifecycle ----------

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning($"Second ResourceManager on '{name}' ignored. Only one is allowed.", this);
                Destroy(this);
                return;
            }

            Instance = this;
            if (clock == null)
                clock = FindFirstObjectByType<SimulationClock>();
            if (clock == null)
                Debug.LogError("ResourceManager needs a SimulationClock in the scene.", this);

            Money = startingMoney;
            Eco = startingEco;
            Population = startingPopulation;
            Happiness = startingHappiness;
        }

        void OnEnable()
        {
            if (clock != null) clock.Ticked += OnTick;
        }

        void OnDisable()
        {
            if (clock != null) clock.Ticked -= OnTick;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        // Lets the HUD draw the starting values before the first tick.
        void Start() => ResourcesChanged?.Invoke(this);

        // ---------- Simulation ----------

        /// <summary>Sum of every building's yearly yield, i.e. the city's projected net per year.</summary>
        public ResourceYield GetYearlyNet()
        {
            ResourceYield total = ResourceYield.Zero;

            // Walk backwards so dead entries can be removed mid-loop.
            for (int index = registeredSources.Count - 1; index >= 0; index--)
            {
                IYieldSource source = registeredSources[index];

                // A destroyed Unity object isn't C# null, so it needs the "== null" check on UnityEngine.Object.
                bool sourceWasDestroyed = source == null || (source is UnityEngine.Object unityObject && unityObject == null);
                if (sourceWasDestroyed)
                {
                    registeredSources.RemoveAt(index);
                    continue;
                }

                total += source.YearlyYield;
            }
            return total;
        }

        void OnTick(SimulationClock tickingClock)
        {
            if (IsGameOver)
                return;

            // Yields are per year, so each tick applies its share of the year.
            ResourceYield deltaThisTick = GetYearlyNet() * (1f / tickingClock.TicksPerYear);
            deltaThisTick.happiness = 0f; // No passive happiness: it's only earned by clicking pop-ups.
            LastTickDelta = deltaThisTick;
            Apply(deltaThisTick);
            UpdateTotalYields(tickingClock);
        }

        void Apply(ResourceYield delta)
        {
            Money += delta.money;
            Eco += delta.eco;
            Population += delta.population;
            Happiness = Mathf.Max(0f, Happiness + delta.happiness);
            ResourcesChanged?.Invoke(this);
            CheckForGameOver();
        }

        /// <summary>
        /// Adds the amount that was counted this tick to the BuildingYield's total yield.
        /// </summary>
        void UpdateTotalYields(SimulationClock tickingClock)
        {
            for (int index = registeredSources.Count - 1; index >= 0; index--)
            {
                if (!(registeredSources[index] is BuildingYield)) continue;
                BuildingYield source = (BuildingYield)registeredSources[index];

                // A destroyed Unity object isn't C# null, so it needs the "== null" check on UnityEngine.Object.
                bool sourceWasDestroyed = source == null || (source is UnityEngine.Object unityObject && unityObject == null);
                if (sourceWasDestroyed)
                {
                    registeredSources.RemoveAt(index);
                    continue;
                }

                source.TotalYield.money += source.YearlyYield.money * (1f / tickingClock.TicksPerYear);
                source.TotalYield.eco += source.YearlyYield.eco * (1f / tickingClock.TicksPerYear);
                source.TotalYield.happiness += source.YearlyYield.happiness * (1f / tickingClock.TicksPerYear);
                source.TotalYield.population += source.YearlyYield.population * (1f / tickingClock.TicksPerYear);
            }
        }

        // ---------- API for other systems ----------

        /// <summary>One-off gain or loss (events, disasters, demolition refunds). Can trigger game over.</summary>
        public void AddResources(ResourceYield delta)
        {
            if (!IsGameOver)
                Apply(delta);
        }

        /// <summary>
        /// True if the player can pay this and still have money left. Spending all
        /// your money is blocked so that building something can't instantly end the game.
        /// </summary>
        public bool CanAfford(float cost) => !IsGameOver && cost >= 0f && Money - cost > 0f;

        /// <summary>Use for building placement costs. Returns false (and changes nothing) if unaffordable.</summary>
        public bool TrySpend(float cost)
        {
            if (!CanAfford(cost))
                return false;

            Money -= cost;
            ResourcesChanged?.Invoke(this);
            return true;
        }

        // ---------- Game over ----------

        void CheckForGameOver()
        {
            GameOverReason reason = GameOverReason.None;
            if (Money <= 0f) reason |= GameOverReason.Bankrupt;
            // Eco is not a fail state: it starts at 0 and the audits check it instead.
            if (Population <= 0f) reason |= GameOverReason.Depopulated;

            if (reason == GameOverReason.None)
                return;

            EndGame(reason);
        }

        /// <summary>Ends the game because the city ran out of audit chances. Called by AuditScreen.</summary>
        public void FailAudit()
        {
            if (!IsGameOver)
                EndGame(GameOverReason.FailedAudit);
        }

        void EndGame(GameOverReason reason)
        {
            // Don't show negative numbers on the game-over screen.
            Money = Mathf.Max(0f, Money);
            Population = Mathf.Max(0f, Population);

            IsGameOver = true;
            GameOverReason = reason;

            if (clock != null)
                clock.Halt(reason.ToString());

            ResourcesChanged?.Invoke(this);
            GameOver?.Invoke(reason);
        }

        /// <summary>Removes happiness points (e.g. research). Won't go below 0; check the balance first.</summary>
        public void SpendHappiness(float amount)
        {
            Happiness = Mathf.Max(0f, Happiness - amount);
            ResourcesChanged?.Invoke(this);
        }

        /// <summary>Adds happiness points (e.g. from a clicked pop-up).</summary>
        public void GainHappiness(float amount)
        {
            Happiness = Mathf.Max(0f, Happiness + amount);
            ResourcesChanged?.Invoke(this);
        }
    }
}
