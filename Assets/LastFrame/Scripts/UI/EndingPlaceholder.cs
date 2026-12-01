using System.Collections; // IEnumerator for the sequence
using LastFrame.Core; // SetFlow (tapes of the run)
using TMPro; // TextMeshProUGUI
using UnityEngine; // MonoBehaviour, Canvas
using UnityEngine.InputSystem; // Keyboard, Mouse, Gamepad (any key)
using UnityEngine.Playables; // PlayableDirector (real cinematic)
using UnityEngine.SceneManagement; // SceneManager
using UnityEngine.UI; // Image, CanvasScaler

namespace LastFrame.UI // UI scripts of Last Frame
{
    /// <summary>
    /// Placeholder for the ending cinematic (issue #12) until Oscar and Laura make the real one.
    /// GDD: "with all her memories back, Ollie is the most complete cartoon in the studio and they put her on the air, live".
    /// It appears by itself when 21_Ending loads without a cinematic (no PlayableDirector with a timeline), so the team scene is not edited.
    /// Lines fade in one by one, then the ON AIR sign and the tapes recovered; any key goes on.
    /// </summary>
    public class EndingPlaceholder : MonoBehaviour // Ending (placeholder)
    {
        public const string EndingScene = "21_Ending"; // Scene that shows it

        [SerializeField] string[] m_lines = // Placeholder script (GDD)
        {
            "Cinta tras cinta, Ollie recuperó cada recuerdo.",
            "Ahora es la caricatura más completa del estudio.",
            "Y esta noche sale al aire en vivo.",
        };
        [SerializeField] float m_lineFade = 0.8f; // Seconds to fade each line in
        [SerializeField] float m_linePause = 1.4f; // Seconds between lines
        [Tooltip("Scene after the ending. The results screen (#19) goes here when it exists.")]
        [SerializeField] string m_nextScene = SetFlow.MainMenu; // Next
        [SerializeField] Color m_paper = new Color(0.95f, 0.93f, 0.88f); // Text
        [SerializeField] Color m_onAir = new Color(0.85f, 0.18f, 0.2f); // ON AIR red

        TextMeshProUGUI m_text; // Story lines
        TextMeshProUGUI m_sign; // ON AIR
        TextMeshProUGUI m_tapes; // Tapes x/5
        TextMeshProUGUI m_prompt; // Press any key
        bool m_canContinue; // True once everything is shown

        // Adds the placeholder when the ending scene has no real cinematic yet.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded; // Avoid double hooks
            SceneManager.sceneLoaded += OnSceneLoaded; // Check every scene
        }

        // Creates the placeholder in 21_Ending if nothing else plays there.
        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != EndingScene || FindFirstObjectByType<EndingPlaceholder>()) return; // Not the ending, or already there
            foreach (var director in FindObjectsByType<PlayableDirector>(FindObjectsSortMode.None)) if (director.playableAsset) return; // Real cinematic exists
            new GameObject("Ending (placeholder)").AddComponent<EndingPlaceholder>(); // Temporary ending
        }

        // Builds the screen and plays the sequence.
        void Start()
        {
            Build(); // UI
            StartCoroutine(Play()); // Sequence
        }

        // Waits for any key once the sequence is done.
        void Update()
        {
            if (!m_canContinue || !AnyPressed()) return; // Not yet
            m_canContinue = false; // Only once
            SceneManager.LoadScene(Application.CanStreamedLevelBeLoaded(m_nextScene) ? m_nextScene : SetFlow.MainMenu); // Go on
        }

        // Lines one by one, then the ON AIR sign and the tape count.
        IEnumerator Play()
        {
            yield return new WaitForSeconds(0.6f); // Black beat
            string shown = ""; // Lines already on screen
            foreach (string line in m_lines) // Each line
            {
                for (float t = 0f; t < m_lineFade; t += Time.deltaTime) // Fade this line in
                {
                    m_text.text = shown + $"<alpha=#{Mathf.RoundToInt(255 * t / m_lineFade):X2}>{line}"; // Partial alpha
                    yield return null; // Next frame
                }
                shown += line + "\n\n"; // Fully shown
                m_text.text = shown; // Solid
                yield return new WaitForSeconds(m_linePause); // Let it read
            }
            m_sign.gameObject.SetActive(true); // ON AIR
            m_tapes.text = $"Cintas recuperadas: {SetFlow.LastRunTapes}/5"; // Run result
            m_tapes.gameObject.SetActive(true); // Show
            yield return new WaitForSeconds(1.2f); // Beat
            m_prompt.gameObject.SetActive(true); // Continue hint
            m_canContinue = true; // Accept input
        }

        // True when any key, mouse button or gamepad button was pressed this frame.
        static bool AnyPressed()
        {
            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) return true; // Keyboard
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true; // Click
            return Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame; // Gamepad
        }

        // Black overlay canvas with the story text, the ON AIR sign, the tape count and the prompt.
        void Build()
        {
            var root = new GameObject("EndingUI", typeof(Canvas), typeof(CanvasScaler)); // Own canvas
            root.transform.SetParent(transform, false); // Tidy hierarchy
            var canvas = root.GetComponent<Canvas>(); // Canvas
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; // Full screen
            canvas.sortingOrder = 100; // On top
            var scaler = root.GetComponent<CanvasScaler>(); // Resolution independence
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; // Scale with screen
            scaler.referenceResolution = new Vector2(1920, 1080); // Reference size
            NewRect("Black", root.transform, Vector2.zero, Vector2.one).gameObject.AddComponent<Image>().color = Color.black; // Background

            m_text = NewText("Story", root.transform, new Vector2(0.15f, 0.42f), new Vector2(0.85f, 0.85f), 46, m_paper); // Lines
            m_sign = NewText("OnAir", root.transform, new Vector2(0.35f, 0.26f), new Vector2(0.65f, 0.38f), 72, m_onAir); // ON AIR
            m_sign.text = "● AL AIRE"; // Live sign
            m_sign.fontStyle = FontStyles.Bold; // Bold
            m_tapes = NewText("Tapes", root.transform, new Vector2(0.3f, 0.17f), new Vector2(0.7f, 0.25f), 36, m_paper); // Tapes x/5
            m_prompt = NewText("Prompt", root.transform, new Vector2(0.3f, 0.05f), new Vector2(0.7f, 0.11f), 26, new Color(m_paper.r, m_paper.g, m_paper.b, 0.6f)); // Hint
            m_prompt.text = "[ Cinemática provisional ]   Pulsa cualquier tecla para continuar"; // Placeholder note
            m_sign.gameObject.SetActive(false); // Hidden until the end
            m_tapes.gameObject.SetActive(false); // Hidden until the end
            m_prompt.gameObject.SetActive(false); // Hidden until the end
        }

        // Centered TextMeshPro label between two anchors.
        static TextMeshProUGUI NewText(string name, Transform parent, Vector2 min, Vector2 max, float size, Color color)
        {
            var text = NewRect(name, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>(); // Label
            text.alignment = TextAlignmentOptions.Center; // Centered
            text.fontSize = size; // Size
            text.color = color; // Color
            text.raycastTarget = false; // No clicks
            text.text = ""; // Empty at start
            return text; // Ready
        }

        // Creates a stretched RectTransform between two anchors.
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
