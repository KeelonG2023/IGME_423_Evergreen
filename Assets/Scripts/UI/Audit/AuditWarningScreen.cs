using Evergreen.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace Evergreen.UI
{
    /// <summary>
    /// "Audit in 3 years" heads-up. AuditScreen calls Show() on schedule; this pauses the clock,
    /// shows the targets next to the city's current money and eco, and resumes on close.
    /// </summary>
    public class AuditWarningScreen : MonoBehaviour
    {
        [SerializeField] SimulationClock clock;
        [SerializeField] ResourceManager resources;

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
        [SerializeField] Button closeButton;

        [Header("Bar scale (value that fills a bar)")]
        [SerializeField] float moneyFullAt = 400f;
        [SerializeField] float ecoFullAt = 100f;

        bool isOpen;

        public bool IsOpen => isOpen;

        void Awake()
        {
            if (clock == null) clock = FindFirstObjectByType<SimulationClock>();
            if (resources == null) resources = FindFirstObjectByType<ResourceManager>();
            if (root == null) root = gameObject;
            if (root != gameObject) root.SetActive(false);
        }

        void Start()
        {
            if (closeButton != null) closeButton.onClick.AddListener(Close);
        }

        void Update()
        {
            if (isOpen && clock != null && !clock.IsPaused && !clock.IsHalted)
                clock.Pause();
        }

        public void Show(AuditScreen audits, int auditYear, int yearsAway)
        {
            if (resources == null || resources.IsGameOver) return;

            float minMoney = audits != null ? audits.MinMoney : 0f;
            float minEco = audits != null ? audits.MinEco : 0f;
            int number = audits != null ? audits.AuditsDone + 1 : 1;
            int total = audits != null ? audits.TotalAudits : 1;

            if (kickerText != null) kickerText.text = $"HEADS UP - AUDIT {number} OF {total}";
            if (titleText != null) titleText.text = yearsAway == 1 ? "Audit next year!" : $"Audit in {yearsAway} years!";
            if (subtitleText != null)
                subtitleText.text = $"Inspectors arrive in Year {auditYear}. Earn at least ${minMoney:N0}/yr and have {minEco:N0} Eco.";

            if (chancesText != null && audits != null)
            {
                int left = audits.ChancesLeft;
                chancesText.text = left == 1
                    ? "<color=#FF7A6B>Last chance</color> - failing ends the game"
                    : $"{left} chances left";
            }

            float income = AuditScreen.Income(resources);
            bool moneyShort = income < minMoney;
            bool ecoShort = resources.Eco < minEco;
            if (moneyRow != null)
                moneyRow.Set($"${Mathf.FloorToInt(income):N0} / ${minMoney:N0} per yr", income / moneyFullAt, moneyShort);
            if (ecoRow != null)
                ecoRow.Set($"{Mathf.FloorToInt(resources.Eco):N0} / {minEco:N0}", resources.Eco / ecoFullAt, ecoShort);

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
        }
    }
}
