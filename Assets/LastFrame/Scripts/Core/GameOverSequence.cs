using System; // Action delegates for events
using System.Collections; // IEnumerator for coroutines
using System.Collections.Generic; // List of enemies
using LastFrame.Enemies; // EnemyAI, EnemyState
using LastFrame.Player; // PlayerHealth
using LastFrame.UI;
using TMPro; // TextMeshProUGUI
using UnityEngine; // MonoBehaviour, Time
using UnityEngine.InputSystem; // Keyboard, Mouse, Gamepad (skip)
using UnityEngine.SceneManagement; // SceneManager
using UnityEngine.UI; // Canvas, Image, CanvasScaler

namespace LastFrame.Core // Shared scripts of Last Frame
{
    /// <summary>
    /// Game over when Ollie runs out of hearts (issue #9, no time limit for now).
    /// Sequence: Ollie fades out (erased) -> a frame of the AI cartoons erasing her -> her score -> back to the start of the game.
    /// While the set has retries left (SetFlow.RetriesPerSet), the frame also offers to try the set again.
    /// The UI is built at runtime as a placeholder; the frame sprite and texts are Inspector fields for the final art (UI/art team).
    /// Score is provisional until the results screen and S-E rating exist (#19): time, times detected, enemies erased.
    /// </summary>
    public class GameOverSequence : MonoBehaviour // Lose flow controller
    {
        [Header("Source")]
        [SerializeField] PlayerHealth m_player; // Empty = the first PlayerHealth in the scene

        [Header("1. Erase")]
        [SerializeField] float m_eraseDuration = 1f; // Seconds Ollie takes to fade out
        [Tooltip("Sprites that fade out. Empty = every SpriteRenderer under the player.")]
        [SerializeField] SpriteRenderer[] m_ollieSprites; // Ollie's drawing

        [Header("2. Frame (enemies erasing Ollie)")]
        [SerializeField] Sprite m_erasedFrame; // Final art (empty = placeholder text)
        [SerializeField] Sprite m_timeUpFrame;
        [SerializeField] string m_frameTitle = "BORRADA"; // Title over the frame
        [SerializeField, TextArea] string m_framePlaceholder = k_erasedCopy; // Shown while there is no art
        [SerializeField] float m_frameDuration = 3f; // Seconds on screen (skippable)
        [SerializeField] string m_timeUpTitle = "SE ACABÓ EL TIEMPO"; // Title when the set timer reaches zero
        [SerializeField, TextArea] string m_timeUpPlaceholder = k_timeUpCopy; // GDD: the door is sealed
        // Final copy (05/12). Old "[ Cuadro provisional ]" texts saved in scenes are replaced by these at runtime.
        const string k_erasedCopy = "Las caricaturas de IA borraron a Ollie de un borronazo.\n<size=70%>Pero un buen dibujo siempre vuelve a la mesa de animación...</size>";
        const string k_timeUpCopy = "La puerta del set se selló y todo cayó en el olvido.\n<size=70%>En el plató, cada segundo cuenta.</size>";

        [Header("3. Score (provisional until #19)")]
        [SerializeField] string m_scoreTitle = "TU TOMA"; // Title of the score screen
        [SerializeField] float m_scoreDuration = 6f; // Seconds on screen (skippable)

        [Header("4. Back to the start")]
        [Tooltip("Scene of the start of the game (e.g. 01_MainMenu). It must be in Build Settings. Empty = 01_MainMenu (GDD). Not loadable = reload this scene (prototype).")]
        [SerializeField] string m_startScene = ""; // Start of the game
        [SerializeField] string m_continueHint = "Pulsa cualquier tecla para continuar"; // Footer text
        [SerializeField] float m_minTimeBeforeSkip = 0.5f; // Avoids skipping by accident with the key that was held

        [Header("Look (placeholder)")]
        [SerializeField] Color m_background = new Color(0.04f, 0.04f, 0.07f, 0.96f); // Ink black
        [SerializeField] Color m_textColor = new Color(0.95f, 0.93f, 0.88f); // Paper white
        [SerializeField] int m_sortingOrder = 100; // Above the HUD

        readonly List<EnemyAI> m_enemies = new List<EnemyAI>(); // Enemies watched for the score
        readonly Dictionary<EnemyAI, EnemyState> m_lastStates = new Dictionary<EnemyAI, EnemyState>(); // Previous state per enemy
        float m_startTime; // Time the level started (for the score)
        int m_timesDetected; // Times an enemy started chasing
        int m_enemiesErased; // Enemies erased in this set
        int m_heartsLost; // 09/12: hearts lost in this set (results of each set)
        int m_lastHearts = -1; // Hearts last time they changed
        bool m_running; // True while the sequence plays

        Canvas m_canvas; // Runtime canvas
        Image m_frameImage; // Frame art
        TextMeshProUGUI m_title, m_body, m_footer; // Texts

        public int TimesDetected => m_timesDetected; // For other systems (results #19)
        /// <summary>Enemies erased in this set.</summary>
        public int EnemiesErased => m_enemiesErased; // Results of each set
        /// <summary>Hearts Ollie lost in this set.</summary>
        public int HeartsLost => m_heartsLost; // Results of each set
        /// <summary>Seconds played in this set (pauses and cinematics do not count).</summary>
        public float TimeInSet => Time.time - m_startTime; // Results of each set
        /// <summary>True when the game over came from the set timer instead of the hearts.</summary>
        public bool ByTime { get; private set; } // Cause (analytics, results)
        public event Action OnGameOverStarted; // Ollie was erased (music, sound)
        public event Action OnGameOverFinished; // Right before leaving the scene

        // Finds the player and the enemies and starts counting.
        void Start()
        {
            if (!m_player) m_player = FindFirstObjectByType<PlayerHealth>(); // Default player
            if (m_player) { m_player.OnDied += HandleDied; m_player.OnHeartsChanged += HandleHearts; m_lastHearts = m_player.Hearts; } // Listen for 0 hearts and for each lost heart
            else Debug.LogWarning("[GameOverSequence] No PlayerHealth in the scene.", this); // Nothing to watch
            m_enemies.AddRange(FindObjectsByType<EnemyAI>(FindObjectsSortMode.None)); // Enemies for the score
            foreach (var e in m_enemies) m_lastStates[e] = e.State; // Initial states
            m_startTime = Time.time; // Level start
            EnemyAI.OnEnemyErased += HandleEnemyErased;
        }

        // Stops listening.
        void OnDestroy()
        {
            if (m_player) { m_player.OnDied -= HandleDied; m_player.OnHeartsChanged -= HandleHearts; } // Unhook
            if (m_running) Time.timeScale = 1f; // Never leave the game frozen
            EnemyAI.OnEnemyErased -= HandleEnemyErased;
        }

        // Counts every time an enemy starts chasing Ollie.
        void Update()
        {
            if (m_running) return; // Score is frozen
            foreach (var e in m_enemies) // Each enemy
            {
                if (!e) continue; // Destroyed
                EnemyState now = e.State; // Current state
                if (now == EnemyState.Chase && m_lastStates[e] != EnemyState.Chase) m_timesDetected++; // New detection
                m_lastStates[e] = now; // Remember
            }
        }

        /// <summary>The set timer reached zero: Ollie stops and the lose sequence plays with the time-up title.</summary>
        public void TimeUp()
        {
            if (m_running) return; // Already playing
            ByTime = true; // Cause
            if (m_player) foreach (var b in m_player.GetComponents<Behaviour>()) if (b is PlayerMovement || b is PlayerInputReader) b.enabled = false; // Ollie stops
            HandleDied(); // Same sequence
        }

        // 0 hearts: plays the lose sequence once.
        void HandleDied()
        {
            if (m_running) return; // Already playing
            m_running = true; // Lock
            StartCoroutine(Sequence()); // Go
        }

        // Erase -> frame -> score -> start of the game.
        IEnumerator Sequence()
        {
            OnGameOverStarted?.Invoke(); // Listeners
            float survived = Time.time - m_startTime; // Time alive in this level
            int erased = m_enemiesErased;
            if (!ByTime)
            {
                yield return FadeOllie();
            }

            Time.timeScale = 0f;

            var gameOverUI = FindFirstObjectByType<GameOverUI>(
                FindObjectsInactive.Include
            );

            if (gameOverUI != null)
            {
                gameOverUI.Show(ByTime);
            }
            else
            {
                BuildUI();
                ShowFrame();
            }

            // While the set has retries left, Ollie chooses between trying it again and leaving.
            RetryChoiceUI choice = gameOverUI != null && SetFlow.RetriesLeft > 0 ? RetryChoiceUI.Show(gameOverUI, SetFlow.RetriesLeft) : null; // Null = no retries left, or no HUD buttons to copy
            if (choice != null) yield return new WaitUntil(() => choice.Decided); // Waits for a button (works at time scale 0)
            else yield return WaitOrSkip(m_frameDuration); // Old flow

            if (choice != null && choice.WantsRetry) // Try the same set again
            {
                OnGameOverFinished?.Invoke(); // Listeners
                Time.timeScale = 1f; // Unfreeze before loading
                SetFlow.RetrySet(); // Restart the set
                yield break; // No score and no menu
            }

            if (gameOverUI != null)
            {
                gameOverUI.Hide();
            }

            var resultsUI = FindFirstObjectByType<ResultsUI>(FindObjectsInactive.Include);

            if (resultsUI != null)
            {
                resultsUI.Show(
                    survived,
                    m_timesDetected,
                    erased
                );
            }
            else
            {
                BuildUI();
                ShowScore(survived, erased);
            }

            yield return WaitOrSkip(m_scoreDuration);

            if (resultsUI != null)
            {
                resultsUI.Hide();
            }

            OnGameOverFinished?.Invoke(); // Listeners
            Time.timeScale = 1f; // Unfreeze before loading
            SetFlow.ResetRun(); // Game over ends the run: new random order and no carried ink or tapes
            LoadStart(); // 4. Start of the game
        }

        // Fades Ollie's sprites to transparent (she is erased).
        IEnumerator FadeOllie()
        {
            if (m_ollieSprites == null || m_ollieSprites.Length == 0) m_ollieSprites = m_player.GetComponentsInChildren<SpriteRenderer>(); // Default sprites
            var start = new Color[m_ollieSprites.Length]; // Original colors
            for (int i = 0; i < m_ollieSprites.Length; i++) if (m_ollieSprites[i]) start[i] = m_ollieSprites[i].color; // Save
            for (float t = 0f; t < m_eraseDuration; t += Time.unscaledDeltaTime) // Fade loop
            {
                float a = 1f - t / m_eraseDuration; // 1 -> 0
                for (int i = 0; i < m_ollieSprites.Length; i++) if (m_ollieSprites[i]) m_ollieSprites[i].color = new Color(start[i].r, start[i].g, start[i].b, start[i].a * a); // Apply
                yield return null; // Next frame
            }
            foreach (var s in m_ollieSprites) if (s) s.enabled = false; // Gone
        }

        // Waits the given seconds (unscaled) or until any key / click / button after a short delay.
        IEnumerator WaitOrSkip(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) // Timer
            {
                if (t >= m_minTimeBeforeSkip && SkipPressed()) yield break; // Player skipped
                yield return null; // Next frame
            }
        }

        // True on any key, mouse click or gamepad button this frame.
        static bool SkipPressed()
        {
            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) return true; // Keyboard
            if (Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame)) return true; // Mouse
            if (Gamepad.current != null && (Gamepad.current.buttonSouth.wasPressedThisFrame || Gamepad.current.startButton.wasPressedThisFrame)) return true; // Gamepad
            return false; // Nothing
        }

        // Shows the frame art, or the placeholder text while there is no art.
        void ShowFrame()
        {
            Sprite selectedFrame = ByTime
                ? m_timeUpFrame
                : m_erasedFrame;

            bool hasArt = selectedFrame != null;

            m_frameImage.sprite = selectedFrame;
            m_frameImage.enabled = hasArt;

            // Animated texts (Text Animator, unscaled: they move while the game is paused) - 05/12
            string body = ByTime ? m_timeUpPlaceholder : m_framePlaceholder;
            if (string.IsNullOrEmpty(body) || body.StartsWith("[")) body = ByTime ? k_timeUpCopy : k_erasedCopy; // Old placeholder saved in the scene
            LastFrame.GameFeel.UIJuice.SetText(m_title, hasArt ? "" : (ByTime ? "<wave a=0.5>¡" + m_timeUpTitle + "!</wave>" : "<shake a=0.6>¡" + m_frameTitle + "!</shake>"));
            LastFrame.GameFeel.UIJuice.SetText(m_body, hasArt ? "" : "<wiggle a=0.15>" + body + "</wiggle>");
            if (hasArt) LastFrame.GameFeel.UIJuice.SetText(m_footer, ""); else LastFrame.GameFeel.UIJuice.ContinueHint(m_footer, m_continueHint); // Readable footer
            if (!hasArt) LastFrame.GameFeel.UIJuice.Pop(m_title.transform, 1.25f, 0.45f); // Title stamps in (Feel)
        }

        // Shows the provisional score.
        void ShowScore(float survived, int erased)
        {
            m_frameImage.enabled = false; // Hide the frame
            int minutes = Mathf.FloorToInt(survived / 60f); // mm
            int seconds = Mathf.FloorToInt(survived % 60f); // ss
            string title = m_scoreTitle == "PUNTAJE" ? "TU TOMA" : m_scoreTitle; // Old title saved in the scene
            LastFrame.GameFeel.UIJuice.SetText(m_title, "<bounce>" + title + "</bounce>");
            LastFrame.GameFeel.UIJuice.SetText(m_body, $"<size=75%>Tiempo en el set</size>\n<b>{minutes:00}:{seconds:00}</b>\n<size=75%>Veces que te vieron</size>\n<b>{m_timesDetected}</b>\n<size=75%>Caricaturas borradas</size>\n<b>{erased}</b>"); // Lines
            LastFrame.GameFeel.UIJuice.ContinueHint(m_footer, m_continueHint); // Skip hint, readable
            LastFrame.GameFeel.UIJuice.Pop(m_title.transform); LastFrame.GameFeel.UIJuice.Pop(m_body.transform, 1.08f, 0.35f); // Stamp in
        }

        // Loads the start of the game, or reloads this scene while the menu is not in Build Settings.
        void LoadStart()
        {
            string start = string.IsNullOrEmpty(m_startScene) ? SetFlow.MainMenu : m_startScene; // GDD: game over goes back to the main menu
            if (Application.CanStreamedLevelBeLoaded(start)) { SceneManager.LoadScene(start); return; } // Real start
            Debug.LogWarning($"[GameOverSequence] Scene '{start}' is not in Build Settings. Reloading this scene.", this); // Explain fallback
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex >= 0 ? SceneManager.GetActiveScene().name : SceneManager.GetActiveScene().path); // Prototype restart
        }

        // Builds a full-screen overlay: background, frame image and three texts.
        void BuildUI()
        {
            if (m_canvas) { m_canvas.gameObject.SetActive(true); return; } // Already built
            var root = new GameObject("GameOverUI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)); // Canvas object
            root.transform.SetParent(transform, false); // Keep the hierarchy tidy
            m_canvas = root.GetComponent<Canvas>(); // Canvas
            m_canvas.renderMode = RenderMode.ScreenSpaceOverlay; // On top of everything
            m_canvas.sortingOrder = m_sortingOrder; // Above the HUD
            var scaler = root.GetComponent<CanvasScaler>(); // Resolution independence
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; // Scale with screen
            scaler.referenceResolution = new Vector2(1920, 1080); // Reference size

            var bg = NewRect("Background", root.transform, Vector2.zero, Vector2.one); // Full screen
            bg.gameObject.AddComponent<Image>().color = new Color(m_background.r, m_background.g, m_background.b, 1f);

            m_frameImage = NewRect("Frame", root.transform, Vector2.zero, Vector2.one).gameObject.AddComponent<Image>();
            m_frameImage.preserveAspect = true; // Do not stretch the art
            m_frameImage.enabled = false; // Until there is art

            m_title = NewText("Title", root.transform, new Vector2(0.1f, 0.82f), new Vector2(0.9f, 0.95f), 96, FontStyles.Bold); // Top
            m_body = NewText("Body", root.transform, new Vector2(0.15f, 0.2f), new Vector2(0.85f, 0.8f), 48, FontStyles.Normal); // Middle
            m_footer = NewText("Footer", root.transform, new Vector2(0.1f, 0.04f), new Vector2(0.9f, 0.12f), 32, FontStyles.Italic); // Bottom
        }

        // Creates a stretched RectTransform between two anchors.
        static RectTransform NewRect(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform)); // UI object
            var rt = (RectTransform)go.transform; // Its rect
            rt.SetParent(parent, false); // Under the canvas
            rt.anchorMin = min; rt.anchorMax = max; // Anchors
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; // Fill the anchors
            return rt; // Ready
        }

        // Creates a centered TextMeshPro text in an anchored area.
        TextMeshProUGUI NewText(string name, Transform parent, Vector2 min, Vector2 max, float size, FontStyles style)
        {
            var text = NewRect(name, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>(); // Text component
            text.alignment = TextAlignmentOptions.Center; // Centered
            text.fontSize = size; // Size
            text.fontStyle = style; // Style
            text.color = m_textColor; // Paper white
            var popups = LastFrame.GameFeel.FeelPopups.Instance; if (popups && popups.Font) text.font = popups.Font; // Last Frame font (DynaPuff)
            LastFrame.GameFeel.UIJuice.Outline(text, 0.18f, new Color32(26, 20, 34, 255)); // Ink outline
            text.raycastTarget = false; // No clicks
            return text; // Ready
        }

        // Counts the hearts she loses (healing does not give them back to the count).
        void HandleHearts(int hearts)
        {
            if (!m_running && m_lastHearts >= 0 && hearts < m_lastHearts) m_heartsLost += m_lastHearts - hearts; // Lost
            m_lastHearts = hearts; // Remember
        }

        // Counts the enemies erased in this set.
        void HandleEnemyErased()
        {
            if (m_running) return;

            m_enemiesErased++;
        }
    }
}
