using Evergreen.Systems;
using UnityEngine;
using UnityEngine.UI;

public class AuditWarningScreen : MonoBehaviour
{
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
        {
            closeScreen.gameObject.SetActive(true);
            closeScreen.interactable = true;
            closeScreen.onClick.AddListener(CloseScreen);
        }

        if (root != null)
        {
            root.SetActive(true);
        }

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
        }
    }
}
