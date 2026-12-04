using Evergreen.Systems;
using UnityEngine;

public class NewMonoBehaviourScript : MonoBehaviour
{
    public SimulationClock clock;
    private bool enable;
    public CanvasGroup loc;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        hidePanel();
    }
    public void hidePanel()
    {
        loc.alpha = 0f;
        loc.interactable = false;
        loc.enabled = false;
    }

    public void showPanel()
    {
        loc.alpha = 1.0f;
        loc.interactable = true;
        loc.enabled = true;
    }

    // Update is called once per frame
    void Update()
    {
        //if (clock.CurrentYear == 1 || clock.CurrentYear == 6 || clock.CurrentYear == 11)
        //{
        //    enable = true;
        //}

        //if (enable == true && (clock.CurrentYear == 2 || clock.CurrentYear == 7 || clock.CurrentYear == 12))
        //{
        //    clock.Pause(); // pauses the clock
        //    showPanel();
        //}
    }
}
