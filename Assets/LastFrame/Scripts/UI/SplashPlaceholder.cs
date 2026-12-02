using System.Collections; // IEnumerator for the fades
using LastFrame.Core; // SetFlow (main menu)
using TMPro; // TextMeshProUGUI
using UnityEngine; // MonoBehaviour
using UnityEngine.SceneManagement; // SceneManager

namespace LastFrame.UI // UI scripts of Last Frame
{
    /// <summary>
    /// Placeholder splash until the real one exists: "The Strokes presenta" and the title fade in, then the main menu loads.
    /// Any key skips it. ScreenPlaceholders adds it to 00_Splash when that scene is empty.
    /// </summary>
    public class SplashPlaceholder : MonoBehaviour // Splash (placeholder)
    {
        [SerializeField] float m_fade = 0.7f; // Seconds per fade
        [SerializeField] float m_hold = 1.6f; // Seconds the title stays

        TextMeshProUGUI m_studio; // Team name
        TextMeshProUGUI m_title; // Game title
        bool m_leaving; // True once the menu is loading

        // Builds the screen and plays it.
        void Start()
        {
            var root = PlaceholderUI.NewCanvas(transform, PlaceholderUI.Ink); // Ink black
            m_studio = PlaceholderUI.NewText("Studio", root, new Vector2(0.2f, 0.58f), new Vector2(0.8f, 0.66f), 34, PlaceholderUI.Paper, "The Strokes presenta"); // Team
            m_title = PlaceholderUI.NewText("Title", root, new Vector2(0.1f, 0.38f), new Vector2(0.9f, 0.56f), 120, PlaceholderUI.Mustard, "LAST FRAME"); // Title
            m_title.fontStyle = FontStyles.Bold; // Bold
            m_studio.alpha = 0f; m_title.alpha = 0f; // Start invisible
            StartCoroutine(Play()); // Sequence
        }

        // Any key skips to the menu.
        void Update()
        {
            if (PlaceholderUI.AnyPressed()) GoToMenu(); // Skip
        }

        // Team name, title, hold, then the menu.
        IEnumerator Play()
        {
            yield return Fade(m_studio); // "The Strokes presenta"
            yield return Fade(m_title); // "LAST FRAME"
            yield return new WaitForSeconds(m_hold); // Let it read
            GoToMenu(); // Next
        }

        // Fades a label from invisible to solid.
        IEnumerator Fade(TextMeshProUGUI label)
        {
            for (float t = 0f; t < m_fade; t += Time.deltaTime) { label.alpha = t / m_fade; yield return null; } // Fade in
            label.alpha = 1f; // Solid
        }

        // Loads the main menu once.
        void GoToMenu()
        {
            if (m_leaving) return; // Only once
            m_leaving = true; // Leaving
            SceneManager.LoadScene(SetFlow.MainMenu); // 01_MainMenu
        }
    }
}
