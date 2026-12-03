using LastFrame.Core; // SetFlow (new run)
using UnityEngine; // MonoBehaviour, Application
using UnityEngine.InputSystem; // Keyboard (Enter to play)
using UnityEngine.SceneManagement; // SceneManager

namespace LastFrame.UI // UI scripts of Last Frame
{
    /// <summary>
    /// Placeholder main menu until Laura's real menu exists. GDD: buttons Play, Options, Credits and Exit, Play in mustard.
    /// For the Alpha only Play and Exit work (Exit is hidden in the browser build, where quitting does nothing).
    /// Play starts a new run: prologue if it is in Build Settings, otherwise set 1. ScreenPlaceholders adds it to 01_MainMenu when that scene is empty.
    /// </summary>
    public class MainMenuPlaceholder : MonoBehaviour // Main menu (placeholder)
    {
        public const string PrologueScene = "02_Prologue"; // After Play (GDD)

        bool m_leaving; // True once a scene is loading

        // Builds the menu.
        void Start()
        {
            PlaceholderUI.EnsureEventSystem(); // Buttons need it
            var root = PlaceholderUI.NewCanvas(transform, PlaceholderUI.Ink); // Ink black
            PlaceholderUI.NewText("Title", root, new Vector2(0.1f, 0.62f), new Vector2(0.9f, 0.82f), 120, PlaceholderUI.Mustard, "LAST FRAME").fontStyle = TMPro.FontStyles.Bold; // Title
            PlaceholderUI.NewText("Tagline", root, new Vector2(0.2f, 0.55f), new Vector2(0.8f, 0.62f), 32, PlaceholderUI.Paper, "Escóndete. Recupera tus recuerdos. No dejes que te borren."); // GDD pitch
            var play = PlaceholderUI.NewButton("Jugar", root, new Vector2(0.4f, 0.36f), new Vector2(0.6f, 0.45f), "Jugar", PlaceholderUI.Mustard, PlaceholderUI.Ink); // Play (mustard)
            play.onClick.AddListener(Play); // Start a run
            play.Select(); // Keyboard / gamepad focus
            if (Application.platform != RuntimePlatform.WebGLPlayer) // Quitting does nothing in the browser
            {
                var exit = PlaceholderUI.NewButton("Salir", root, new Vector2(0.4f, 0.24f), new Vector2(0.6f, 0.32f), "Salir", new Color(0.25f, 0.23f, 0.28f), PlaceholderUI.Paper); // Exit
                exit.onClick.AddListener(Quit); // Close the game
            }
            PlaceholderUI.NewText("Note", root, new Vector2(0.25f, 0.04f), new Vector2(0.75f, 0.09f), 22,
                new Color(PlaceholderUI.Paper.r, PlaceholderUI.Paper.g, PlaceholderUI.Paper.b, 0.5f), "[ Menú provisional ]   Enter para jugar"); // Placeholder note
        }

        // Enter also plays (the button already has focus, this is a safety net).
        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame) Play(); // Enter
        }

        // New run: prologue, or set 1 if the prologue is not in the build.
        void Play()
        {
            if (m_leaving) return; // Only once
            m_leaving = true; // Leaving
            SetFlow.ResetRun(); // Clean run (order, ink, tapes)
            SceneManager.LoadScene(Application.CanStreamedLevelBeLoaded(PrologueScene) ? PrologueScene : SetFlow.FirstSet); // Go
        }

        // Closes the game (desktop builds; the editor just logs it).
        void Quit()
        {
            Debug.Log("[MainMenuPlaceholder] Quit"); // Editor feedback
            Application.Quit(); // Desktop build
        }
    }
}
