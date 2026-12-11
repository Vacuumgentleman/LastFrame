using Febucci.TextAnimatorForUnity.TextMeshPro; // TextAnimator_TMP
using MoreMountains.Feedbacks; // MMF_Player, MMF_Scale
using MoreMountains.Tools; // MMTweenType
using TMPro; // TextMeshProUGUI
using UnityEngine; // MonoBehaviour
using UnityEngine.UI; // Image, CanvasScaler

namespace LastFrame.GameFeel // Game feel (Feel) of Last Frame
{
    /// <summary>
    /// Big readable message on the screen (05/12, second pass): the red "¡Por detrás!", "Aún no tienes con qué atacar",
    /// "¡Sin tinta!" and the tutorial hints were small floating words in the world and could not be read.
    /// Now they appear in a dark band in the lower middle of the screen, with a Feel stamp pop and Text Animator letters,
    /// and stay long enough to read. Built by code the first time it is used in a scene.
    /// </summary>
    public class ScreenToast : MonoBehaviour // Screen message band
    {
        const float k_minWidth = 420f;
        const float k_maxWidth = 1100f;
        const float k_minHeight = 110f;
        const float k_horizontalPadding = 120f;
        const float k_verticalPadding = 48f;
        const float k_minHold = 2.2f; // Seconds a message stays at least

        static ScreenToast s_instance; // Scene instance

        CanvasGroup m_group; RectTransform m_band; TextMeshProUGUI m_text; TextAnimator_TMP m_anim; Image m_bg, m_edge; MMF_Player m_pop; // Parts
        float m_hideAt; string m_current; // State

        /// <summary>Shows a message (Text Animator tags allowed). The same text again only extends it.</summary>
        public static void Show(string text, Color color, float hold = k_minHold)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (!s_instance) s_instance = new GameObject("Screen Toast (05/12)").AddComponent<ScreenToast>(); // Lazy, one per scene
            s_instance.ShowInternal(text, color, Mathf.Max(hold, k_minHold));
        }

        void Awake() { s_instance = this; Build(); }
        void OnDestroy() { if (s_instance == this) s_instance = null; }

        void ShowInternal(string text, Color color, float hold)
        {
            m_hideAt = Time.unscaledTime + hold; // Read time
            if (text == m_current && m_group.alpha > 0.5f) return; // Already on screen: just longer
            m_current = text;
            m_text.color = Color.white; // Letters stay white (readable), the color goes to the band edge
            m_edge.color = color; // Preserve the original message color in the fallback.
            m_edge.gameObject.SetActive(!m_bg.sprite);
            m_anim.SetText(text);
            ResizeBand();
            m_group.alpha = 1f;
            m_pop.PlayFeedbacks(); // Stamp in
        }

        // Measure the TMP text after Text Animator has processed its tags.
        void ResizeBand()
        {
            bool autoSize = m_text.enableAutoSizing;
            m_text.enableAutoSizing = false;
            m_text.fontSize = m_text.fontSizeMax;

            Vector2 natural = m_text.GetPreferredValues(m_text.text, 32767f, 32767f);
            float width = Mathf.Clamp(Mathf.Ceil(natural.x + k_horizontalPadding), k_minWidth, k_maxWidth);
            Vector2 wrapped = m_text.GetPreferredValues(m_text.text, width - k_horizontalPadding, 32767f);
            float height = Mathf.Max(k_minHeight, Mathf.Ceil(wrapped.y + k_verticalPadding));
            m_band.sizeDelta = new Vector2(width, height);
            m_text.enableAutoSizing = autoSize;
        }

        void Update()
        {
            if (m_group.alpha <= 0f) return;
            if (Time.unscaledTime > m_hideAt) { m_group.alpha = Mathf.MoveTowards(m_group.alpha, 0f, Time.unscaledDeltaTime * 4f); if (m_group.alpha <= 0f) m_current = null; } // Fade out
        }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 380; // Above the HUD, under the cinematic bars
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;

            var bandGo = new GameObject("Band", typeof(RectTransform)); bandGo.transform.SetParent(transform, false);
            m_band = (RectTransform)bandGo.transform;
            m_band.anchorMin = m_band.anchorMax = new Vector2(0.5f, 0.16f); m_band.sizeDelta = new Vector2(1000f, 200f);
            m_group = bandGo.AddComponent<CanvasGroup>(); m_group.alpha = 0f; m_group.blocksRaycasts = false; m_group.interactable = false;
            m_bg = bandGo.AddComponent<Image>(); m_bg.color = new Color(0.07f, 0.05f, 0.1f, 0.9f); m_bg.raycastTarget = false;
            var panelSprite = Resources.Load<Sprite>("Notifications/UI_HintPanel");
            if (panelSprite)
            {
                m_bg.sprite = panelSprite;
                m_bg.color = Color.white;
                m_bg.type = panelSprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
                m_bg.pixelsPerUnitMultiplier = 3f;
            }

            var edgeGo = new GameObject("Edge", typeof(RectTransform)); edgeGo.transform.SetParent(bandGo.transform, false); // Colored strip on top (the old red)
            var ert = (RectTransform)edgeGo.transform; ert.anchorMin = new Vector2(0f, 1f); ert.anchorMax = Vector2.one; ert.pivot = new Vector2(0.5f, 1f); ert.sizeDelta = new Vector2(0f, 8f);
            m_edge = edgeGo.AddComponent<Image>(); m_edge.raycastTarget = false;

            var textGo = new GameObject("Text", typeof(RectTransform)); textGo.transform.SetParent(bandGo.transform, false);
            var trt = (RectTransform)textGo.transform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = new Vector2(k_horizontalPadding * 0.5f, k_verticalPadding * 0.5f); trt.offsetMax = new Vector2(-k_horizontalPadding * 0.5f, -k_verticalPadding * 0.5f);
            m_text = textGo.AddComponent<TextMeshProUGUI>();
            var fonts = UIFonts.Get(); var popups = FeelPopups.Instance;
            if (fonts && fonts.Body) m_text.font = fonts.Body; else if (popups && popups.Font) m_text.font = popups.Font;
            m_text.fontSize = 44f; m_text.enableAutoSizing = true; m_text.fontSizeMin = 30f; m_text.fontSizeMax = 44f;
            m_text.alignment = TextAlignmentOptions.Center; m_text.margin = new Vector4(0f, 0f, 0f, 12f); m_text.textWrappingMode = TextWrappingModes.Normal; m_text.raycastTarget = false;
            LastFrame.GameFeel.UIJuice.Outline(m_text, 0.2f, new Color32(20, 14, 28, 255));
            m_anim = textGo.AddComponent<TextAnimator_TMP>();
            var settings = UIJuice.Settings; if (settings) m_anim.sharedSettings = settings; // Moves during hit-stop and pause

            var popGo = new GameObject("Feel · Toast pop"); popGo.transform.SetParent(transform, false);
            m_pop = popGo.AddComponent<MMF_Player>();
            m_pop.InitializationMode = MMFeedbacks.InitializationModes.Script; m_pop.CanPlayWhileAlreadyPlaying = true;
            var s = (MMF_Scale)m_pop.AddFeedback(typeof(MMF_Scale));
            s.AnimateScaleTarget = m_band; s.Mode = MMF_Scale.Modes.Absolute; s.UniformScaling = true;
            s.AnimateScaleDuration = 0.3f; s.RemapCurveZero = 0f; s.RemapCurveOne = 1f;
            s.AnimateScaleTweenX = new MMTweenType(new AnimationCurve(new Keyframe(0, 0.94f), new Keyframe(0.6f, 1.02f), new Keyframe(1, 1)));
            s.Timing.TimescaleMode = TimescaleModes.Unscaled;
            if (m_pop.Events == null) m_pop.Events = new MMFeedbacksEvents();
            m_pop.Initialization();
        }
    }
}
