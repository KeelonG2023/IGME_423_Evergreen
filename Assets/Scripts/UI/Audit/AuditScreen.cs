using System;
using System.Collections.Generic;
using Evergreen.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace Evergreen.UI
{
    /// <summary>What happened at one audit. Sent with AuditScreen.AuditCompleted.</summary>
    public struct AuditResult
    {
        public int year;
        public int auditNumber;
        public bool moneyPassed;
        public bool ecoPassed;
        public float money;
        public float eco;
        public int chancesLeft;

        public bool Passed => moneyPassed && ecoPassed;
    }

    /// <summary>
    /// Runs the city audits. When one of the audit years begins, it checks money and eco against
    /// the minimums, pauses the clock and shows the result. Each failed audit costs a chance;
    /// running out ends the game through ResourceManager.FailAudit(), which shows the game-over screen.
    /// Also tells the AuditWarningScreen when an audit is a few years away.
    /// Lives on the HUD prefab (built by Tools > Evergreen > Build Audit Screens).
    /// </summary>
    public class AuditScreen : MonoBehaviour
    {
        [SerializeField] SimulationClock clock;
        [SerializeField] ResourceManager resources;
        [SerializeField] AuditWarningScreen warningScreen;

        [Tooltip("The panel that gets shown. Keep this component on an always-active object outside it.")]
        [SerializeField] GameObject root;

        [Header("Content")]
        [SerializeField] Text kickerText;
        [SerializeField] Text titleText;
        [SerializeField] Text subtitleText;
        [SerializeField] Text chancesText;
        [SerializeField] GameOverMeterRow moneyRow;
        [SerializeField] GameOverMeterRow ecoRow;

        [Header("Buttons")]
        [SerializeField] Button continueButton;

        [Header("Schedule (in-game years)")]
        [Tooltip("The audit runs as each of these years begins. 5/10/15 lines up with the Wild Card draws.")]
        [SerializeField] List<int> auditYears = new List<int> { 5, 10, 15 };
        [Tooltip("How many years before each audit the warning shows up.")]
        [SerializeField, Min(1)] int warningYearsBefore = 3;

        [Header("Rules")]
        [Tooltip("Money needed to pass.")]
        [SerializeField] float minMoney = 200f;
        [Tooltip("Eco score needed to pass.")]
        [SerializeField] float minEco = 25f;
        [Tooltip("How many failed audits the city gets. Losing the last one ends the game.")]
        [SerializeField, Min(1)] int chances = 2;

        [Header("Bar scale (value that fills a bar)")]
        [SerializeField] float moneyFullAt = 10000f;
        [SerializeField] float ecoFullAt = 100f;

        /// <summary>Fires after every audit, before the screen shows (or the game ends). Hook Wild Card draws here.</summary>
        public event Action<AuditResult> AuditCompleted;

        /// <summary>Fires when the player closes the audit card (after the clock resumes). The Wild Card screen draws here.</summary>
        public event Action<AuditResult> Closed;

        public float MinMoney => minMoney;
        public float MinEco => minEco;
        public int ChancesLeft => chancesLeft;
        public int AuditsDone => auditsDone;
        public int TotalAudits => auditYears.Count;
        public bool IsOpen => isOpen;

        int chancesLeft;
        int auditsDone;
        bool isOpen;
        AuditResult lastResult;

        // ---------- Unity lifecycle ----------

        void Awake()
        {
            if (clock == null) clock = FindFirstObjectByType<SimulationClock>();
            if (resources == null) resources = FindFirstObjectByType<ResourceManager>();
            if (warningScreen == null) warningScreen = FindFirstObjectByType<AuditWarningScreen>(FindObjectsInactive.Include);
            if (root == null) root = gameObject;

            chancesLeft = chances;

            // Only hide the panel if it's a separate object; hiding ourselves would stop us hearing the clock.
            if (root != gameObject) root.SetActive(false);
        }

        void OnEnable()
        {
            if (clock != null) clock.YearCompleted += OnYearCompleted;
        }

        void OnDisable()
        {
            if (clock != null) clock.YearCompleted -= OnYearCompleted;
        }

        void Start()
        {
            if (continueButton != null) continueButton.onClick.AddListener(Close);
        }

        void Update()
        {
            // Keep the game paused while the card is up, even if the player hits the pause hotkey.
            if (isOpen && clock != null && !clock.IsPaused && !clock.IsHalted)
                clock.Pause();
        }

        // ---------- Schedule ----------

        void OnYearCompleted(int yearsElapsed)
        {
            if (resources == null || resources.IsGameOver) return;

            int year = clock.CurrentYear; // The year that just started.

            if (auditYears.Contains(year))
                RunAudit(year);
            else if (warningScreen != null && auditYears.Contains(year + warningYearsBefore))
                warningScreen.Show(this, year + warningYearsBefore, warningYearsBefore);
        }

        /// <summary>Checks the city now. Normally called by the schedule; public for testing.</summary>
        public void RunAudit(int year)
        {
            if (resources == null || resources.IsGameOver) return;

            auditsDone++;
            var result = new AuditResult
            {
                year = year,
                auditNumber = auditsDone,
                money = resources.Money,
                eco = resources.Eco,
                moneyPassed = resources.Money >= minMoney,
                ecoPassed = resources.Eco >= minEco,
            };

            if (!result.Passed) chancesLeft--;
            result.chancesLeft = chancesLeft;

            AuditCompleted?.Invoke(result);

            if (!result.Passed && chancesLeft <= 0)
            {
                resources.FailAudit(); // Game-over screen takes it from here.
                return;
            }

            Show(result);
        }

        // ---------- Showing the screen ----------

        void Show(AuditResult result)
        {
            lastResult = result;
            if (kickerText != null) kickerText.text = $"CITY AUDIT {result.auditNumber} OF {TotalAudits}";
            if (titleText != null) titleText.text = result.Passed ? "Audit passed!" : "Audit failed!";

            if (subtitleText != null)
            {
                if (result.Passed)
                {
                    subtitleText.text = $"The inspectors signed off on Year {result.year}.";
                }
                else
                {
                    var misses = new List<string>();
                    if (!result.moneyPassed) misses.Add($"Money (needs ${minMoney:N0})");
                    if (!result.ecoPassed) misses.Add($"Eco (needs {minEco:N0})");
                    subtitleText.text = "Below target: " + string.Join(" & ", misses) + ".";
                }
            }

            if (chancesText != null)
            {
                string plural = chancesLeft == 1 ? "chance" : "chances";
                chancesText.text = result.Passed
                    ? $"{chancesLeft} {plural} left"
                    : $"You lost a chance. <color=#FF7A6B>{chancesLeft} {plural} left</color>";
            }

            if (moneyRow != null)
                moneyRow.Set($"${Mathf.FloorToInt(result.money):N0} / ${minMoney:N0}", result.money / moneyFullAt, !result.moneyPassed);
            if (ecoRow != null)
                ecoRow.Set($"{Mathf.FloorToInt(result.eco):N0} / {minEco:N0}", result.eco / ecoFullAt, !result.ecoPassed);

            root.SetActive(true);
            isOpen = true;
            if (clock != null) clock.Pause();
        }

        public void Close()
        {
            if (!isOpen) return;
            isOpen = false;
            root.SetActive(false);
            if (clock != null) clock.Resume();
            Closed?.Invoke(lastResult);
        }

        // ---------- Debug (right-click the component in the Inspector) ----------

        [ContextMenu("Run Audit Now")]
        void DebugRunAudit()
        {
            if (Application.isPlaying && clock != null) RunAudit(clock.CurrentYear);
        }

        [ContextMenu("Show Warning Now")]
        void DebugShowWarning()
        {
            if (Application.isPlaying && clock != null && warningScreen != null)
                warningScreen.Show(this, clock.CurrentYear + warningYearsBefore, warningYearsBefore);
        }
    }
}
