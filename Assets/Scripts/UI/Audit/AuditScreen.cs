using Evergreen.Systems;
using Evergreen.UI;
using UnityEngine;
using UnityEngine.UI;

public class AuditScreen : MonoBehaviour
{
    public SimulationClock clock; // In game clock
    public ResourceManager manager; // The resource manager of the current game
    public CanvasGroup loc; // The canvas group that is going to hide or appear


    private bool enable = false; // This var stops the if statement in update from it constantly triggering
    private bool moneyFail;
    private bool ecoFail;
    private int numOfChances = 2; // Remaining chances left before game over
    private int numOfAudit = 0; // Tracks the amount of audits that have been triggered

    // lines 13 to 28 is from GameOverScreen script
    [Tooltip("The panel that gets shown. Keep this component on an always-active object outside it.")]
    [SerializeField] GameObject root;

    [Header("Content")]
    [SerializeField] Text titleText;
    [SerializeField] Text subtitleText;
    [SerializeField] Text passOrFail;
    [SerializeField] Text chancesRemaining;
    [SerializeField] GameOverMeterRow moneyRow;
    [SerializeField] GameOverMeterRow ecoRow;

    [Header("Bar scale (value that fills a bar)")]
    [SerializeField] float moneyFullAt = 10000f;
    [SerializeField] float ecoFullAt = 100f;

    [Header("Buttons")]
    [SerializeField] Button closeScreen;

    void Start()
    {

        if(closeScreen != null)
        {
            closeScreen.gameObject.SetActive(true);
            closeScreen.interactable = true;
            closeScreen.onClick.AddListener(ClosedAuditScreen);
        }

        if(root != null)
        {
            root.SetActive(true);
        }

        hide(); // Hides the screen
    }

    void Awake()
    {
        if (clock == null) clock = FindFirstObjectByType<SimulationClock>();
        if (manager == null) manager = FindFirstObjectByType<ResourceManager>();
        if (root == null) root = gameObject;
    }

    // Method for the close button
    public void ClosedAuditScreen()
    {
        //Debug.Log("Hiding panel"); // For debugging
        hide(); // Hides the screen
        clock.Resume(); // Resumes time in the game
    }

    // Hides the screeen
    public void hide()
    {
        loc.alpha = 0f; // changes the alpha of the canvas group
        loc.interactable = false; // Changes interactable of the canavas group
        loc.enabled = false; // To prevent the if statement conditions from constantly being fufilled
    }

    // Makes the screen appear
    public void show()
    {
        loc.alpha = 1f; // changes the alpha of the canvas group
        loc.interactable = true; // Changes interactable of the canavas group
        loc.enabled = true; // To prevent the if statement conditions from constantly being fufilled
    }

    // Setting up the audit screen with changing values
    public void Audited()
    {
        //Debug.Log("Auditted method is triggered");
        //enable = false;
        
        show(); // Makes the screen appear

        subtitleText.text = "This is audit " + numOfAudit; // Changes the text in the subtitleText text box
        chancesRemaining.text = "Chances remaining " + numOfChances; // Changes the text in the chancesRemaining text box

        // Sees if the player passes or fail the audit check
        if (manager.Money >= 200 && manager.Eco >= 0)
        {
            passOrFail.text = "You passed this audit"; // Changes the text in the passOrFail text box
            moneyFail = false; 
            ecoFail = false;
            FillMeterRows(moneyFail, ecoFail); // Fills the meter
        }
        else
        {
            passOrFail.text = "You failed this audit"; // Changes the text in the passOrFail text box

            numOfChances--; // Subtracting from the numOfChances
            moneyFail = true;
            ecoFail = true;

            FillMeterRows(moneyFail, ecoFail); // Fills the meter
        }

        if(numOfChances <= 0)
        {
            // game over line of code
        }
    }

    void FillMeterRows(bool moneyFail, bool ecoFail)
    { 
        if (manager == null) return;

        if (moneyRow != null)
            moneyRow.Set($"${Mathf.FloorToInt(manager.Money):N0}", manager.Money / moneyFullAt, moneyFail);
        
        if (ecoRow != null)
            ecoRow.Set($"{Mathf.FloorToInt(manager.Eco):N0}", manager.Eco / ecoFullAt, ecoFail);
    }

    void Update()
    {
        // To reenable the enable var
        if (clock.CurrentYear == 4 || clock.CurrentYear == 9 || clock.CurrentYear == 14)
        {
            enable = true;
        }

        // Once the clock reachs the certain years and enable is set true then audit screen appears
        if (enable == true && (clock.CurrentYear == 5 || clock.CurrentYear == 10 || clock.CurrentYear == 15))
        {
            numOfAudit++; // Increase numOfAudit
            Debug.Log("Passed first check"); // To test if the if statment is working properly
            clock.Pause(); // passes time in the game
            Audited(); // Calls audit method
        }
    }
}
