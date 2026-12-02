using LastFrame.Core; // SetFlow (first set)
using UnityEngine; // SerializeField

namespace LastFrame.UI // UI scripts of Last Frame
{
    /// <summary>
    /// Placeholder for the prologue "the last frame" until the real cinematic exists.
    /// GDD: after Play, an old tape shows the last frame in which Ollie was on the air; the image freezes: that is her last frame.
    /// ScreenPlaceholders adds it to 02_Prologue when that scene is empty. Any key starts set 1.
    /// </summary>
    public class ProloguePlaceholder : StoryScreenPlaceholder // Prologue (placeholder)
    {
        [SerializeField] string[] m_lines = // Placeholder script (GDD story)
        {
            "Ollie fue la estrella de una caricatura de los años 80.",
            "Su show fue cancelado y ella quedó olvidada en el estudio.",
            "Esta cinta guarda el último cuadro en que salió al aire: su last frame.",
        };

        protected override string[] Lines => m_lines; // Script
        protected override string NextScene => SetFlow.FirstSet; // The tutorial
    }
}
