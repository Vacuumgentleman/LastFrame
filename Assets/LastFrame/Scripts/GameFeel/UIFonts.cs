using TMPro; // TMP_FontAsset
using UnityEngine; // ScriptableObject

namespace LastFrame.GameFeel // Game feel (Feel) of Last Frame
{
    /// <summary>
    /// The two Last Frame fonts, reachable from code in any scene (05/12): Resources/LF_UIFonts points to the font assets
    /// (it does not copy them). Used by screen messages, continue hints and the intro subtitles.
    /// </summary>
    [CreateAssetMenu(menuName = "Last Frame/UI Fonts", fileName = "LF_UIFonts")]
    public class UIFonts : ScriptableObject // Font references
    {
        public TMP_FontAsset Title; // Caprasimo (big titles)
        public TMP_FontAsset Body; // DynaPuff Bold (hints, subtitles)

        static UIFonts s_cached; // Loaded once

        /// <summary>The project fonts, or null if the setup tool has not created the asset yet.</summary>
        public static UIFonts Get()
        {
            if (!s_cached) s_cached = Resources.Load<UIFonts>("LF_UIFonts");
            return s_cached;
        }
    }
}
