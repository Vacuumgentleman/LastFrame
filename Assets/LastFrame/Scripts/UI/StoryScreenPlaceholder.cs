using System.Collections; // IEnumerator for the sequence
using TMPro; // TextMeshProUGUI
using UnityEngine; // MonoBehaviour
using UnityEngine.SceneManagement; // SceneManager

namespace LastFrame.UI // UI scripts of Last Frame
{
    /// <summary>
    /// Base of the placeholder cinematics (prologue and ending): black screen, story lines that fade in one by one,
    /// an optional extra at the end, then "press any key" loads the next scene.
    /// Each cinematic only gives its lines, its next scene and its extra (open/closed principle).
    /// </summary>
    public abstract class StoryScreenPlaceholder : MonoBehaviour // Placeholder cinematic
    {
        [SerializeField] float m_lineFade = 0.8f; // Seconds to fade each line in
        [SerializeField] float m_linePause = 1.4f; // Seconds between lines

        protected Transform Root { get; private set; } // Canvas root for extras
        TextMeshProUGUI m_text; // Story lines
        TextMeshProUGUI m_prompt; // Press any key
        bool m_canContinue; // True once everything is shown

        /// <summary>Story lines, in order.</summary>
        protected abstract string[] Lines { get; } // Script
        /// <summary>Scene loaded when the player continues.</summary>
        protected abstract string NextScene { get; } // Where to go

        /// <summary>Shown after the last line (e.g. the ON AIR sign). Default: nothing.</summary>
        protected virtual IEnumerator AfterLines() { yield break; } // Optional extra

        // Builds the screen and plays the sequence.
        void Start()
        {
            Root = PlaceholderUI.NewCanvas(transform, Color.black); // Black overlay
            m_text = PlaceholderUI.NewText("Story", Root, new Vector2(0.12f, 0.42f), new Vector2(0.88f, 0.88f), 46, PlaceholderUI.Paper); // Lines
            m_prompt = PlaceholderUI.NewText("Prompt", Root, new Vector2(0.15f, 0.04f), new Vector2(0.85f, 0.12f), 34, PlaceholderUI.Paper); // Hint
            // 05/12, fifth pass: the default font and the grey "[ Cinemática provisional ]" footer looked unfinished.
            var fonts = LastFrame.GameFeel.UIFonts.Get();
            if (fonts && fonts.Body) m_text.font = fonts.Body; // Last Frame font
            LastFrame.GameFeel.UIJuice.Outline(m_text, 0.12f, new Color32(26, 20, 34, 255)); // Soft ink edge
            LastFrame.GameFeel.UIJuice.ContinueHint(m_prompt); // Same footer as the other screens
            m_prompt.gameObject.SetActive(false); // Hidden until the end
            StartCoroutine(Play()); // Sequence
        }

        // Waits for any key once the sequence is done.
        void Update()
        {
            if (!m_canContinue || !PlaceholderUI.AnyPressed()) return; // Not yet
            m_canContinue = false; // Only once
            SceneManager.LoadScene(NextScene); // Go on
        }

        // Lines one by one, the extra, then the prompt.
        IEnumerator Play()
        {
            yield return new WaitForSeconds(0.6f); // Black beat
            string shown = ""; // Lines already on screen
            foreach (string line in Lines) // Each line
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
            yield return AfterLines(); // Optional extra
            m_prompt.gameObject.SetActive(true); // Continue hint
            m_canContinue = true; // Accept input
        }
    }
}
