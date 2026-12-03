using System.Collections; // IEnumerator for the extra
using LastFrame.Core; // SetFlow (tapes of the run)
using UnityEngine; // Color, WaitForSeconds

namespace LastFrame.UI // UI scripts of Last Frame
{
    /// <summary>
    /// Placeholder for the ending cinematic (issue #12) until Oscar and Laura make the real one.
    /// GDD: "with all her memories back, Ollie is the most complete cartoon in the studio and they put her on the air, live".
    /// After the lines it shows the ON AIR sign and the tapes recovered. ScreenPlaceholders adds it to 21_Ending when that scene is empty.
    /// </summary>
    public class EndingPlaceholder : StoryScreenPlaceholder // Ending (placeholder)
    {
        public const string EndingSceneName = "21_Ending"; // Scene that shows it

        [SerializeField] string[] m_lines = // Placeholder script (GDD)
        {
            "Cinta tras cinta, Ollie recuperó cada recuerdo.",
            "Ahora es la caricatura más completa del estudio.",
            "Y esta noche sale al aire en vivo.",
        };
        [Tooltip("Scene after the ending. The results screen (#19) goes here when it exists.")]
        [SerializeField] string m_nextScene = SetFlow.MainMenu; // Next
        [SerializeField] Color m_onAir = new Color(0.85f, 0.18f, 0.2f); // ON AIR red

        protected override string[] Lines => m_lines; // Script
        protected override string NextScene => m_nextScene; // Menu for now

        // ON AIR sign and the tape count of the run.
        protected override IEnumerator AfterLines()
        {
            var sign = PlaceholderUI.NewText("OnAir", Root, new Vector2(0.35f, 0.26f), new Vector2(0.65f, 0.38f), 72, m_onAir, "● AL AIRE"); // Live sign
            sign.fontStyle = TMPro.FontStyles.Bold; // Bold
            PlaceholderUI.NewText("Tapes", Root, new Vector2(0.3f, 0.17f), new Vector2(0.7f, 0.25f), 36, PlaceholderUI.Paper, $"Cintas recuperadas: {SetFlow.LastRunTapes}/5"); // Run result
            yield return new WaitForSeconds(1.2f); // Beat
        }
    }
}
