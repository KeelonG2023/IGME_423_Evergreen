using Evergreen.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace Evergreen.UI
{
<<<<<<< Updated upstream
    public SimulationClock clock; // The in-game clock
    public CanvasGroup loc; // The canvas group that is going to hide or appear
    private bool enable; // This var stops the if statement in update from it constantly triggering

    [Tooltip("The panel that gets shown. Keep this component on an always-active object outside it.")]
    [SerializeField] GameObject root;

    [Header("Content")]
    [SerializeField] Text titleText;
    [SerializeField] Text subtitleText;

    [Header("Buttons")]
    [SerializeField] Button closeScreen;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {

        if (closeScreen != null)
=======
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
        [SerializeField] float moneyFullAt = 10000f;
        [SerializeField] float ecoFullAt = 100f;

        bool isOpen;

        public bool IsOpen => isOpen;

        void Awake()
>>>>>>> Stashed changes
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
                subtitleText.text = $"Inspectors arrive in Year {auditYear}. Have at least ${minMoney:N0} and {minEco:N0} Eco.";

            if (chancesText != null && audits != null)
            {
                int left = audits.ChancesLeft;
                chancesText.text = left == 1
                    ? "<color=#FF7A6B>Last chance</color> - failing ends the game"
                    : $"{left} chances left";
            }

            bool moneyShort = resources.Money < minMoney;
            bool ecoShort = resources.Eco < minEco;
            if (moneyRow != null)
                moneyRow.Set($"${Mathf.FloorToInt(resources.Money):N0} / ${minMoney:N0}", resources.Money / moneyFullAt, moneyShort);
            if (ecoRow != null)
                ecoRow.Set($"{Mathf.FloorToInt(resources.Eco):N0} / {minEco:N0}", resources.Eco / ecoFullAt, ecoShort);

            root.SetActive(true);
            isOpen = true;
            if (clock != null) clock.Pause();
        }

<<<<<<< Updated upstream
        hidePanel();
    }

    void Awake()
    {
        if (clock == null) clock = FindFirstObjectByType<SimulationClock>();
        if (root == null) root = gameObject;
    }

    public void CloseScreen()
    {
        //Debug.Log("Hiding panel"); // For debugging
        hidePanel();
        clock.Resume(); // Resumes the clock
    }

    // Setting up the audit warning screen with changing value
    public void warning()
    {
        enable = false;
        subtitleText.text = "The auidt is happpening in 3 years";
    }

    public void hidePanel()
    {
        loc.alpha = 0f; // changes the alpha of the canvas group
        loc.interactable = false; // Changes interactable of the canavas group
        loc.enabled = false; // To prevent the if statement conditions from constantly being fufilled
    }

    public void showPanel()
    {
        loc.alpha = 1f; // changes the alpha of the canvas group
        loc.interactable = true; // Changes interactable of the canavas group
        loc.enabled = true; // To prevent the if statement conditions from constantly being fufilled
    }


    // Update is called once per frame
    void Update()
    {
        // To reenable the enable var
        if (clock.CurrentYear == 1 || clock.CurrentYear == 6 || clock.CurrentYear == 11)
        {
            enable = true;
        }

        // Once the clock reachs the certain years and enable is set true then audit screen appears
        if (enable == true && (clock.CurrentYear == 2 || clock.CurrentYear == 7 || clock.CurrentYear == 12) )
        {
            warning();
            clock.Pause(); // pauses the clock
            showPanel();
=======
        public void Close()
        {
            if (!isOpen) return;
            isOpen = false;
            root.SetActive(false);
            if (clock != null) clock.Resume();
>>>>>>> Stashed changes
        }
    }
}
