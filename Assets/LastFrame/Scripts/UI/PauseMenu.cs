using System; // Action
using LastFrame.Audio; // VolumeSettings
using LastFrame.Core; // GameOverSequence, SetFlow
using LastFrame.Player; // PlayerMovement, PlayerInputReader
using System.Collections.Generic; // List
using TMPro; // FontStyles
using UnityEngine; // MonoBehaviour, Time, Resources
using UnityEngine.EventSystems; // EventSystem (gamepad selection)
using UnityEngine.InputSystem; // Keyboard, Gamepad
using UnityEngine.SceneManagement; // SceneManager
using UnityEngine.UI; // Button

namespace LastFrame.UI // UI scripts of Last Frame
{
    /// <summary>
    /// In-game pause (GDD: pause with Esc). Esc or the gamepad Start button freezes the set, turns off Ollie's controls
    /// and shows a code-built placeholder screen: "PAUSA", the volume panel (Resources/UI/PF_PanelVolumen) and the buttons
    /// Continuar / Salir al menú. It creates itself in every scene that has Ollie (no scene or prefab to edit), and it is not
    /// available during the game over. Laura's pause design can replace BuildUI later; the pause logic stays the same.
    /// </summary>
    public class PauseMenu : MonoBehaviour // Pause controller
    {
        const string VolumePanelPath = "UI/PF_PanelVolumen"; // Resources path of the volume panel
        const int SortingOrder = 90; // Above HUD (0), timer (40) and boss bar (50); below the game over (100)

        /// <summary>True while the game is paused.</summary>
        public static bool IsPaused { get; private set; } // Global state
        /// <summary>Raised when the pause opens (true) or closes (false).</summary>
        public static event Action<bool> OnPauseChanged; // For sound, HUD...

        bool m_ownsPause;
        GameObject m_root; // Pause screen (built on first use)
        Button m_continue; // Selected first (gamepad)
        readonly List<Behaviour> m_disabledInput = new List<Behaviour>(); // Input readers this pause turned off
        readonly List<GameOverSequence> m_gameOvers = new List<GameOverSequence>(); // Listened lose flows
        float m_timeScaleBefore = 1f; // Restored on resume
        bool m_gameOver; // The lose flow started: no pause

        // Hooks the scene loads when the game starts.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            IsPaused = false; // Fresh state (domain reload off)
            OnPauseChanged = null;
            SceneManager.sceneLoaded -= OnSceneLoaded; // Avoid double hooks
            SceneManager.sceneLoaded += OnSceneLoaded; // Check every scene
        }

        // The first scene of a Play session may load before the hook (Editor): check it once it is loaded.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CheckFirstScene() => OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single); // Same check

        // Adds the pause to scenes where Ollie plays.

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;

            if (!FindFirstObjectByType<PlayerMovement>()) return;

            // The official HUD already provides the pause system.
            var officialPause = FindFirstObjectByType<PauseController>();

            if (officialPause && officialPause.isActiveAndEnabled)
                return;

            if (FindFirstObjectByType<PauseMenu>()) return;

            new GameObject("PauseMenu").AddComponent<PauseMenu>();
        }


        // Listens to the lose flow so the pause never opens on top of it.
        void Start()
        {
            m_gameOvers.AddRange(FindObjectsByType<GameOverSequence>(FindObjectsSortMode.None)); // Usually one per set
            foreach (var gameOver in m_gameOvers) gameOver.OnGameOverStarted += HandleGameOver; // Subscribe
        }

        // Never leaves the game frozen or the controls off when the scene closes.
        void OnDestroy()
        {
            foreach (var gameOver in m_gameOvers) if (gameOver) gameOver.OnGameOverStarted -= HandleGameOver; // Unsubscribe
            if (m_ownsPause) SetPaused(false); // Scene unloaded while paused
        }

        // Toggles the pause with Esc / Start.
        void Update()
        {
            if (!PausePressed()) return; // Nothing to do
            if (m_ownsPause) Resume(); // Second press closes it
            else Pause(); // First press opens it
        }

        /// <summary>Opens the pause: freezes the set, turns off Ollie's controls and shows the screen.</summary>
        public void Pause()
        {
            if (IsPaused || m_gameOver || Time.timeScale <= 0f) return; // Already paused, losing, or frozen by something else
            if (!m_root) BuildUI(); // First time
            m_timeScaleBefore = Time.timeScale; // Usually 1
            SetPaused(true); // Freeze
        }

        /// <summary>Closes the pause and returns to the set.</summary>
        public void Resume()
        {
            if (!m_ownsPause) return; // Not paused
            SetPaused(false); // Unfreeze
        }

        // Applies or removes the pause.
        void SetPaused(bool paused)
        {
            m_ownsPause = paused;
            Time.timeScale = paused ? 0f : (m_timeScaleBefore > 0f ? m_timeScaleBefore : 1f); // Freeze or restore
            SetPlayerInput(!paused); // Ollie ignores clicks on the menu
            if (m_root) m_root.SetActive(paused); // Screen
            if (paused && m_continue && EventSystem.current) EventSystem.current.SetSelectedGameObject(m_continue.gameObject); // Gamepad starts on Continuar
            if (!paused) VolumeSettings.Save(); // Keep the volumes chosen here
            PublishPauseState(paused);
        }

        internal static void PublishPauseState(bool paused)
        {
            if (IsPaused == paused) return;
            IsPaused = paused;
            OnPauseChanged?.Invoke(paused);
        }

        // Turns Ollie's input readers off while paused, and back on only the ones this pause turned off.
        void SetPlayerInput(bool on)
        {
            if (!on)
            {
                m_disabledInput.Clear(); // New pause
                foreach (var reader in FindObjectsByType<PlayerInputReader>(FindObjectsSortMode.None))
                    if (reader.enabled) { reader.enabled = false; m_disabledInput.Add(reader); } // Remember it
                return;
            }
            foreach (var reader in m_disabledInput) if (reader) reader.enabled = true; // Controls back
            m_disabledInput.Clear(); // Done
        }

        // Leaves the set: unfreezes and loads the main menu (SetFlow ends the run when leaving the sets).
        void QuitToMenu()
        {
            SetPaused(false); // Never load frozen
            SetFlow.LoadScene(SetFlow.MainMenu); // Back to the menu; the next Play starts a new run
        }

        // The lose flow started: close the pause and block it.
        void HandleGameOver()
        {
            m_gameOver = true; // No more pause in this set
            if (m_ownsPause) Resume(); // Just in case
        }

        // True on the frame Esc or the gamepad Start button goes down.
        static bool PausePressed()
        {
            if (Keyboard.current != null && (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.pKey.wasPressedThisFrame)) return true; // Esc or P (in browser fullscreen Esc only leaves fullscreen)
            return Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame; // Gamepad
        }

        // Builds the placeholder pause screen (code only, like the other placeholders).
        void BuildUI()
        {
            PlaceholderUI.EnsureEventSystem(); // Buttons and sliders need one
            var ink = PlaceholderUI.Ink; // Background color
            var canvas = PlaceholderUI.NewCanvas(transform, new Color(ink.r, ink.g, ink.b, 0.78f), SortingOrder); // Dims the set behind
            m_root = canvas.gameObject; // Shown / hidden
            m_root.name = "PauseMenu UI"; // Readable hierarchy
            PlaceholderUI.NewText("Titulo", canvas, new Vector2(0f, 0.80f), new Vector2(1f, 0.93f), 96, PlaceholderUI.Mustard, "PAUSA").fontStyle = FontStyles.Bold; // Title

            var panelPrefab = Resources.Load<GameObject>(VolumePanelPath); // Shared with the options menu
            if (panelPrefab) ((RectTransform)Instantiate(panelPrefab, canvas).transform).anchoredPosition = new Vector2(0f, 40f); // Volume sliders in the middle
            else Debug.LogWarning($"[PauseMenu] No volume panel at Resources/{VolumePanelPath}."); // Setup hint

            m_continue = PlaceholderUI.NewButton("Btn_Continuar", canvas, new Vector2(0.29f, 0.11f), new Vector2(0.49f, 0.2f), "Continuar", PlaceholderUI.Mustard, ink); // Main action
            m_continue.onClick.AddListener(Resume); // Back to the set
            var quit = PlaceholderUI.NewButton("Btn_SalirMenu", canvas, new Vector2(0.51f, 0.11f), new Vector2(0.71f, 0.2f), "Salir al menú", new Color(0.3f, 0.28f, 0.32f), PlaceholderUI.Paper); // Secondary action
            quit.onClick.AddListener(QuitToMenu); // Ends the run
            PlaceholderUI.NewText("Ayuda", canvas, new Vector2(0f, 0.04f), new Vector2(1f, 0.09f), 28, new Color(1f, 1f, 1f, 0.55f), "P / Esc · continuar"); // Hint
            m_root.SetActive(false); // Hidden until SetPaused
        }
    }
}
