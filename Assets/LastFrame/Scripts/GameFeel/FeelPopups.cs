using System.Collections.Generic; // Pool
using Febucci.TextAnimatorForUnity; // AnimatorSettingsScriptable
using Febucci.TextAnimatorForUnity.TextMeshPro; // TextAnimator_TMP
using MoreMountains.Feedbacks; // MMF_Player, MMF_Position, MMF_Scale
using MoreMountains.Tools; // MMTweenType, MMTween
using TMPro; // TextMeshPro
using UnityEngine; // MonoBehaviour

namespace LastFrame.GameFeel // Game feel (Feel) of Last Frame
{
    /// <summary>
    /// Floating words in the world ("+1 tinta", "¡Por detrás!", "!"): Text Animator makes the letters wave, bounce or shake,
    /// and a Feel MMF Player pops them in, lifts them and shrinks them away. Pooled, unscaled time (works during hit-stop).
    /// </summary>
    public class FeelPopups : MonoBehaviour // World popup texts
    {
        [SerializeField] TMP_FontAsset m_font; // DynaPuff (Last Frame font). Empty = TMP default
        [SerializeField] AnimatorSettingsScriptable m_animatorSettings; // Text Animator shared settings (unscaled)
        [SerializeField] float m_fontSize = 4f; // World font size
        [SerializeField] float m_rise = 1.1f; // Meters it goes up
        [SerializeField] float m_life = 1.1f; // Seconds on screen
        [SerializeField, Min(1)] int m_poolSize = 8; // Popups at once

        static FeelPopups s_instance; // Scene instance
        readonly List<Popup> m_pool = new List<Popup>(); // Reusable popups
        int m_next; // Round robin index

        /// <summary>The scene's popups (null if the scene has no game feel prefab).</summary>
        public static FeelPopups Instance => s_instance; // Shortcut
        /// <summary>Font and Text Animator settings shared with other world texts (backstab hint, zzz).</summary>
        public TMP_FontAsset Font => m_font;
        public AnimatorSettingsScriptable AnimatorSettings => m_animatorSettings;

        class Popup // One pooled popup
        {
            public GameObject Root; // Moves and scales
            public TextMeshPro Text; // Letters
            public TextAnimator_TMP Animator; // Letter effects
            public MMF_Player Player; // Feel motion
            public MMF_Position Rise; // Lift
            public MMF_Scale PopOut; // Shrink away
            public float HideAt; // When it is recycled
        }

        void Awake()
        {
            s_instance = this; // Register
            for (int i = 0; i < m_poolSize; i++) m_pool.Add(Create(i)); // Prepare the pool
        }

        void OnDestroy() { if (s_instance == this) s_instance = null; } // Unregister

        /// <summary>Shows a floating text at a world point. Rich text and Text Animator tags allowed (&lt;wave&gt;, &lt;shake&gt;, {fade}...).</summary>
        public static void Show(string text, Vector3 position, Color color, float scale = 1f, float life = -1f)
        {
            if (s_instance) s_instance.ShowInternal(text, position, color, scale, life > 0f ? life : s_instance.m_life); // Only with the prefab in the scene
        }

        // Recycles popups whose time is over.
        void Update()
        {
            foreach (var p in m_pool) if (p.Root.activeSelf && Time.unscaledTime >= p.HideAt) p.Root.SetActive(false); // Back to the pool
        }

        void ShowInternal(string text, Vector3 position, Color color, float scale, float life)
        {
            Popup p = m_pool[m_next]; m_next = (m_next + 1) % m_pool.Count; // Oldest popup
            p.Root.SetActive(true); // Wake it up
            p.Root.transform.position = position; // Where it starts
            p.Root.transform.localScale = Vector3.one * scale; // Base size
            var cam = Camera.main; if (cam) p.Root.transform.rotation = cam.transform.rotation; // Face the camera
            p.Text.color = color; // Tint
            p.Animator.SetText(text.Replace("<shake>", "<shake a=0.25>")); // Letters with their effects (a full shake scatters letters this small)
            p.Rise.InitialPosition = position; // From here
            p.Rise.DestinationPosition = position + Vector3.up * m_rise; // Up
            p.Rise.AnimatePositionDuration = life; // How long it floats
            p.PopOut.Timing.InitialDelay = Mathf.Max(0f, life - 0.2f); // Shrink at the end
            p.Player.StopFeedbacks(); // Restart cleanly
            p.Player.ComputeCachedTotalDuration(); // New timings
            p.Player.PlayFeedbacks(position, 1f); // Pop, rise, shrink
            p.HideAt = Time.unscaledTime + life + 0.05f; // Recycle after the motion
        }

        // Builds one popup: TextMeshPro + Text Animator + a Feel player (pop in, rise, shrink out).
        Popup Create(int index)
        {
            var go = new GameObject("Popup " + index); // Root
            go.transform.SetParent(transform, false); // Keep the scene tidy
            var tmp = go.AddComponent<TextMeshPro>(); // World text
            if (m_font) tmp.font = m_font; // Last Frame font
            tmp.fontSize = m_fontSize; // Readable from the top camera
            tmp.alignment = TextAlignmentOptions.Center; // Centered
            tmp.textWrappingMode = TextWrappingModes.NoWrap; // One line
            LastFrame.GameFeel.UIJuice.Outline(tmp, 0.22f, new Color32(26, 20, 34, 255)); // Dark ink
            tmp.sortingOrder = 50; // Above the sprites
            tmp.rectTransform.sizeDelta = new Vector2(12f, 3f); // Room for a short phrase
            var anim = go.AddComponent<TextAnimator_TMP>(); // Letter effects
            if (m_animatorSettings) anim.sharedSettings = m_animatorSettings; // Unscaled time settings

            var player = go.AddComponent<MMF_Player>(); // Feel motion
            player.InitializationMode = MMFeedbacks.InitializationModes.Script; // We initialize it
            player.CanPlayWhileAlreadyPlaying = true; // Reused quickly

            var popIn = (MMF_Scale)player.AddFeedback(typeof(MMF_Scale)); // Pop in
            popIn.Label = "Pop in";
            popIn.AnimateScaleTarget = go.transform;
            popIn.Mode = MMF_Scale.Modes.Absolute;
            popIn.AnimateScaleDuration = 0.25f;
            popIn.RemapCurveZero = 0f; popIn.RemapCurveOne = 1f; // 0 -> 1 with overshoot
            popIn.UniformScaling = true;
            popIn.AnimateScaleTweenX = new MMTweenType(new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.6f, 1.25f), new Keyframe(1, 1)));
            popIn.Timing.TimescaleMode = TimescaleModes.Unscaled; // Works during hit-stop

            var rise = (MMF_Position)player.AddFeedback(typeof(MMF_Position)); // Lift
            rise.Label = "Rise";
            rise.AnimatePositionTarget = go;
            rise.Mode = MMF_Position.Modes.AtoB;
            rise.Space = MMF_Position.Spaces.World;
            rise.RelativePosition = false;
            rise.DeterminePositionsOnPlay = true; // Starts where it is shown (without this, Feel keeps the old position and every text floats at (0, 0, 0))
            rise.AllowAdditivePlays = true; // A reused popup starts over
            rise.AnimatePositionDuration = m_life;
            rise.AnimatePositionTween = new MMTweenType(MMTween.MMTweenCurve.EaseOutCubic);
            rise.Timing.TimescaleMode = TimescaleModes.Unscaled;

            var popOut = (MMF_Scale)player.AddFeedback(typeof(MMF_Scale)); // Shrink away
            popOut.Label = "Pop out";
            popOut.AnimateScaleTarget = go.transform;
            popOut.Mode = MMF_Scale.Modes.Absolute;
            popOut.AnimateScaleDuration = 0.2f;
            popOut.RemapCurveZero = 0f; popOut.RemapCurveOne = 1f; // 1 -> 0
            popOut.UniformScaling = true;
            popOut.AnimateScaleTweenX = new MMTweenType(new AnimationCurve(new Keyframe(0, 1), new Keyframe(1, 0)));
            popOut.Timing.InitialDelay = Mathf.Max(0f, m_life - 0.2f); // At the end
            popOut.Timing.TimescaleMode = TimescaleModes.Unscaled;

            player.Initialization(); // Ready
            go.SetActive(false); // Hidden until used
            return new Popup { Root = go, Text = tmp, Animator = anim, Player = player, Rise = rise, PopOut = popOut }; // Pooled
        }
    }
}
