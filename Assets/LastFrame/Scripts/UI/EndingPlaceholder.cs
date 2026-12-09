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

        // 05/12, fifth pass (team): Ollie does not go back on the air. Old lines: "Ahora es la caricatura más completa del
        // estudio." / "Y esta noche sale al aire en vivo."
        [SerializeField] string[] m_lines = // Ending script
        {
            "Cinta tras cinta, Ollie recuperó cada recuerdo.",
            "Ahora está completa.",
            "Puede que nunca vuelva a salir al aire...",
            "...pero sabe que las máquinas no la reemplazarán.",
        };
        [Tooltip("Scene after the ending. The results screen (#19) goes here when it exists.")]
        [SerializeField] string m_nextScene = SetFlow.MainMenu; // Next
        [SerializeField] Color m_onAir = new Color(0.85f, 0.18f, 0.2f); // ON AIR red

        protected override string[] Lines => m_lines; // Script
        protected override string NextScene => m_nextScene; // Menu for now

        // ON AIR sign and the tape count of the run.
        protected override IEnumerator AfterLines()
        {
            // The ON AIR sign said she went on the air; now the ending stamps FIN (the sign colour is kept).
            var fonts = LastFrame.GameFeel.UIFonts.Get();
            var sign = PlaceholderUI.NewText("Fin", Root, new Vector2(0.35f, 0.24f), new Vector2(0.65f, 0.38f), 96, m_onAir);
            if (fonts && fonts.Title) sign.font = fonts.Title;
            LastFrame.GameFeel.UIJuice.SetText(sign, "<bounce a=0.3>FIN</bounce>");
            LastFrame.GameFeel.UIJuice.Pop(sign.transform, 1.25f, 0.45f); // Stamp
            var tapes = PlaceholderUI.NewText("Tapes", Root, new Vector2(0.3f, 0.15f), new Vector2(0.7f, 0.23f), 36, PlaceholderUI.Paper, $"Cintas recuperadas: {SetFlow.LastRunTapes}/5"); // Run result
            if (fonts && fonts.Body) tapes.font = fonts.Body;
            yield return new WaitForSeconds(1.2f); // Beat
        }
    }
}
