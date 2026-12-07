using Febucci.TextAnimatorForUnity; // AnimatorSettingsScriptable
using Febucci.TextAnimatorForUnity.TextMeshPro; // TextAnimator_TMP
using MoreMountains.Feedbacks; // MMF_Player, MMF_Scale
using MoreMountains.Tools; // MMTweenType
using TMPro; // TMP_Text
using UnityEngine; // Transform

namespace LastFrame.GameFeel // Game feel (Feel) of Last Frame
{
    /// <summary>
    /// Juice for menu and screen texts (05/12): Text Animator letter effects that keep moving while the game is paused
    /// (unscaled settings from Resources), and a Feel stamp pop for titles. Safe to call on any TMP text.
    /// </summary>
    public static class UIJuice // Text Animator + Feel helpers for UI
    {
        const string k_settings = "TextAnimator/LF_AnimatorSettings_Unscaled"; // Resources path (copied by the setup tool)
        static AnimatorSettingsScriptable s_settings; // Cached

        /// <summary>Text Animator settings that run in unscaled time (null if not copied to Resources yet).</summary>
        public static AnimatorSettingsScriptable Settings
        {
            get { if (!s_settings) s_settings = Resources.Load<AnimatorSettingsScriptable>(k_settings); return s_settings; }
        }

        /// <summary>Sets a text with Text Animator tags (&lt;wave&gt;, &lt;shake&gt;, &lt;bounce&gt;...), adding the animator if needed.</summary>
        public static void SetText(TMP_Text text, string value)
        {
            if (!text) return;
            var anim = text.GetComponent<TextAnimator_TMP>();
            if (!anim)
            {
                anim = text.gameObject.AddComponent<TextAnimator_TMP>();
                if (Settings) anim.sharedSettings = Settings; // Moves at time scale 0 (game over, pause)
            }
            anim.SetText(value);
        }

        /// <summary>
        /// "Pulsa cualquier tecla" footers (05/12, second pass): they were small grey italics that could not be read.
        /// Now: Last Frame font, bigger, bold, warm cream letters with a dark ink outline (reads on paper and on black),
        /// and the key words bounce.
        /// </summary>
        public static void ContinueHint(TMP_Text text, string message = "Pulsa cualquier tecla para continuar")
        {
            if (!text) return;
            var fonts = UIFonts.Get();
            if (fonts && fonts.Body) text.font = fonts.Body;
            text.fontStyle = FontStyles.Bold;
            text.fontSize = Mathf.Max(text.fontSize, 40f);
            text.enableAutoSizing = false;
            text.color = new Color(1f, 0.95f, 0.82f);
            Outline(text, 0.28f, new Color32(40, 22, 44, 255));
            text.alpha = 1f;
            string juiced = message.Replace("cualquier tecla", "<bounce a=0.5><color=#F2C14E>cualquier tecla</color></bounce>");
            SetText(text, "<wave a=0.25>" + juiced + "</wave>");
        }

        /// <summary>
        /// Ink outline on a text through its own material instance. TMP's outlineWidth writes the font's shared material
        /// (every text with that font changes, and the asset is edited during play) and throws on texts that were never enabled.
        /// </summary>
        public static void Outline(TMP_Text text, float width, Color color)
        {
            if (!text || !text.font) return;
            var shared = text.fontSharedMaterial;
            if (!shared || (shared.HasProperty(ShaderUtilities.ID_MainTex) && shared.GetTexture(ShaderUtilities.ID_MainTex) != text.font.atlasTexture))
                text.fontSharedMaterial = text.font.material; // Never enabled yet, or the font was just swapped (the old atlas drew white blocks)
            var mat = text.fontMaterial; // Instance for this text only
            if (!mat) return;
            mat.EnableKeyword(ShaderUtilities.Keyword_Outline);
            mat.SetFloat(ShaderUtilities.ID_OutlineWidth, width);
            mat.SetColor(ShaderUtilities.ID_OutlineColor, color);
        }

        /// <summary>Stamp pop of a title or panel (Feel, unscaled).</summary>
        public static void Pop(Transform target, float overshoot = 1.18f, float duration = 0.4f)
        {
            if (!target || !target.gameObject.activeInHierarchy) return; // Hidden: nothing to pop (Feel needs an awake player)
            var holder = target.Find("Feel · Pop");
            MMF_Player player;
            if (holder) player = holder.GetComponent<MMF_Player>();
            else
            {
                var go = new GameObject("Feel · Pop", typeof(RectTransform)); go.transform.SetParent(target, false);
                player = go.AddComponent<MMF_Player>();
                player.InitializationMode = MMFeedbacks.InitializationModes.Script; player.CanPlayWhileAlreadyPlaying = true;
                var s = (MMF_Scale)player.AddFeedback(typeof(MMF_Scale));
                s.AnimateScaleTarget = target; s.Mode = MMF_Scale.Modes.Absolute; s.UniformScaling = true;
                s.AnimateScaleDuration = duration; s.RemapCurveZero = 0f; s.RemapCurveOne = target.localScale.x;
                s.AnimateScaleTweenX = new MMTweenType(new AnimationCurve(new Keyframe(0, 0.4f), new Keyframe(0.55f, overshoot), new Keyframe(1, 1)));
                s.Timing.TimescaleMode = TimescaleModes.Unscaled;
                if (player.Events == null) player.Events = new MMFeedbacksEvents(); // Safety if Awake has not run
                player.Initialization();
            }
            player.PlayFeedbacks();
        }
    }
}
