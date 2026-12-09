using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Evergreen.Systems
{
    /// <summary>
    /// Debug: hold R to go back to the main menu (resets the run). No on-screen UI.
    /// A quick tap of R still rotates buildings, since this only fires after the key has been held for holdSeconds.
    /// </summary>
    public class ReturnToMenuHotkey : MonoBehaviour
    {
        [SerializeField] string mainMenuScene = "MainMenu";
        [Tooltip("How long R has to be held.")]
        [SerializeField, Min(0.2f)] float holdSeconds = 1.5f;

        float held;
        bool loading;

        void Update()
        {
            if (loading) return;
            Keyboard keyboard = Keyboard.current;
            bool down = keyboard != null && keyboard.rKey.isPressed;
            held = down ? held + Time.unscaledDeltaTime : 0f;

            if (held >= holdSeconds)
            {
                loading = true;
                ResearchUnlocks.Clear(); // static, would otherwise survive the scene change
                SceneManager.LoadScene(mainMenuScene);
            }
        }
    }
}
