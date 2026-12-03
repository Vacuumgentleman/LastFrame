using System; // Action delegates for events
using LastFrame.Level; // SetDoor (stop when leaving)
using TMPro; // TextMeshProUGUI
using UnityEngine; // MonoBehaviour
using UnityEngine.SceneManagement; // SceneManager
using UnityEngine.UI; // Canvas, CanvasScaler, Image
using LastFrame.UI;

namespace LastFrame.Core // Shared scripts of Last Frame
{
    /// <summary>
    /// Countdown of a set (GDD time limit, team decision 1/12). It appears by itself in the sets that have a limit in
    /// SO_SetTimerSettings (sets 2-4: 3 minutes), so the team scenes are not edited. The clock is a digital mm:ss at the
    /// top of the screen; in the last minute it turns red and blinks. At zero: game over by time (GameOverSequence.TimeUp).
    /// It stops when Ollie leaves through the door or when she is erased. Uses scaled time, so a pause stops it too.
    /// </summary>
    public class SetTimer : MonoBehaviour // Set countdown
    {
        [SerializeField] Color m_normalColor = new Color(0.95f, 0.93f, 0.88f); // Paper white
        [SerializeField] Color m_warningColor = new Color(0.9f, 0.15f, 0.15f); // Red: little time left
        [SerializeField] Color m_plateColor = new Color(0.05f, 0.05f, 0.08f, 0.75f); // Ink black plate
        [SerializeField] int m_sortingOrder = 40; // Above the game, below the game over

        float m_limit; // Seconds of this set
        float m_warning = 60f; // Warning threshold
        float m_blinkRate = 2f; // Blinks per second
        TextMeshProUGUI m_label; // mm:ss
        bool m_stopped; // Exit or game over

        /// <summary>Seconds left in this set.</summary>
        public float SecondsLeft { get; private set; } // Countdown
        /// <summary>True while the clock is red.</summary>
        public bool IsWarning => SecondsLeft <= m_warning; // Last minute
        public event Action<float> OnTick; // Seconds left (sound, HUD by Laura)
        public event Action OnWarning; // Entered the last minute (music, sound)
        public event Action OnTimeUp; // Zero (analytics, sound)

        bool m_warned; // Warning sent once

        // Adds the timer to every set that has a limit.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded; // Avoid double hooks
            SceneManager.sceneLoaded += OnSceneLoaded; // Check every scene
        }

        // The first scene of a Play session may load before the hook (Editor): check it once it is loaded.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CheckFirstScene() => OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single); // Same check

        // Creates the timer when the loaded set has a limit.
        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single || FindFirstObjectByType<SetTimer>()) return; // Additive load or already there
            var settings = Resources.Load<SetTimerSettings>(SetTimerSettings.ResourceName); // Limits asset (tuned by hand)
            if (!settings) settings = ScriptableObject.CreateInstance<SetTimerSettings>(); // Missing asset: the defaults in code
            float seconds = settings.SecondsFor(scene.name); // This set
            if (seconds <= 0f) return; // No limit here
            var timer = new GameObject("SetTimer").AddComponent<SetTimer>(); // Countdown
            timer.m_limit = seconds; // Limit
            timer.m_warning = settings.WarningSeconds; // Red from here
            timer.m_blinkRate = settings.BlinkRate; // Blink speed
        }

        // Starts counting and listens for the exit and the game over.

        void Start()
        {
            SecondsLeft = m_limit;

            // Use the provisional UI only if the official HUD is missing.
            if (!FindFirstObjectByType<TimerHUD>())
            {
                Build();
            }

            foreach (var door in FindObjectsByType<SetDoor>(
                FindObjectsSortMode.None))
            {
                door.OnExit += Stop;
            }

            var gameOver = FindFirstObjectByType<GameOverSequence>();

            if (gameOver)
                gameOver.OnGameOverStarted += Stop;

            Refresh();
        }


        // Counts down and blinks in the last minute.
        void Update()
        {
            if (m_stopped) return; // Frozen
            SecondsLeft = Mathf.Max(0f, SecondsLeft - Time.deltaTime); // Tick (scaled time: pause stops it)
            OnTick?.Invoke(SecondsLeft); // Listeners
            if (!m_warned && IsWarning) { m_warned = true; OnWarning?.Invoke(); } // Last minute
            Refresh(); // Clock
            if (SecondsLeft <= 0f) TimeUp(); // Zero
        }

        // Shows mm:ss, red and blinking in the last minute.
        void Refresh()
        {
            if (!m_label) return; // Not built
            int total = Mathf.CeilToInt(SecondsLeft); // Whole seconds (03:00 at the start, 00:00 only at zero)
            m_label.text = $"<mspace=0.62em>{total / 60:00}:{total % 60:00}</mspace>"; // Digital clock
            if (!IsWarning || m_stopped) { m_label.color = IsWarning ? m_warningColor : m_normalColor; return; } // Steady
            bool on = Mathf.Repeat(Time.unscaledTime * m_blinkRate, 1f) < 0.5f; // Blink phase
            m_label.color = on ? m_warningColor : new Color(m_warningColor.r, m_warningColor.g, m_warningColor.b, 0.15f); // Red / faded
        }

        // Zero: game over by time.
        void TimeUp()
        {
            Stop(); // Only once
            OnTimeUp?.Invoke(); // Listeners
            Debug.Log($"[SetTimer] Time up in {SceneManager.GetActiveScene().name}", this); // Console
            var gameOver = FindFirstObjectByType<GameOverSequence>(); // Lose screens
            if (gameOver) gameOver.TimeUp(); // "SE ACABÓ EL TIEMPO"
            else SceneManager.LoadScene(SceneManager.GetActiveScene().name); // No game over in this scene: restart it
        }

        // Freezes the clock (exit, game over or time up).
        void Stop() => m_stopped = true; // Frozen

        // Unhooks the events.
        void OnDestroy()
        {
            foreach (var door in FindObjectsByType<SetDoor>(FindObjectsSortMode.None)) if (door) door.OnExit -= Stop; // Unhook
            var gameOver = FindFirstObjectByType<GameOverSequence>(); // Lose screens
            if (gameOver) gameOver.OnGameOverStarted -= Stop; // Unhook
        }

        // Clock at the top center: dark plate and digital digits.
        void Build()
        {
            var root = new GameObject("SetTimerUI", typeof(Canvas), typeof(CanvasScaler)); // Own canvas
            root.transform.SetParent(transform, false); // Tidy hierarchy
            var canvas = root.GetComponent<Canvas>(); // Canvas
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; // On top of the game
            canvas.sortingOrder = m_sortingOrder; // Below the game over
            var scaler = root.GetComponent<CanvasScaler>(); // Resolution independence
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; // Scale with screen
            scaler.referenceResolution = new Vector2(1920, 1080); // Reference size
            var plate = NewRect("Plate", root.transform, new Vector2(0.44f, 0.915f), new Vector2(0.56f, 0.98f)); // Behind the digits
            plate.gameObject.AddComponent<Image>().color = m_plateColor; // Ink black
            m_label = NewRect("Clock", plate, Vector2.zero, Vector2.one).gameObject.AddComponent<TextMeshProUGUI>(); // Digits
            m_label.alignment = TextAlignmentOptions.Center; // Centered
            m_label.fontSize = 52; // Size
            m_label.fontStyle = FontStyles.Bold; // Bold
            m_label.raycastTarget = false; // No clicks
        }

        // Stretched RectTransform between two anchors.
        static RectTransform NewRect(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform)); // UI object
            var rt = (RectTransform)go.transform; // Its rect
            rt.SetParent(parent, false); // Under the parent
            rt.anchorMin = min; rt.anchorMax = max; // Anchors
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; // Fill the anchors
            return rt; // Ready
        }
    }
}
