
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace LastFrame.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasGroup))]
    public class GameOverUI : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private Image defeatIllustration;
        [SerializeField] private TMP_Text defeatTitle;
        [SerializeField] private TMP_Text narrativeText;
        [SerializeField] private TMP_Text continueHint;

        [Header("Defeat Illustrations")]
        [SerializeField] private Sprite erasedSprite;
        [SerializeField] private Sprite timeUpSprite;

        [Header("Narrative Colors")]
        [SerializeField]
        private Color erasedColor =
            new Color32(56, 37, 27, 255);

        [SerializeField]
        private Color timeUpColor =
            new Color32(241, 223, 192, 255);

        [Header("Animation")]
        [SerializeField] private float fadeDuration = 0.65f;
        [SerializeField] private float pulseSpeed = 0.8f;
        [SerializeField, Range(0f, 1f)]
        private float minimumHintAlpha = 0.45f;

        private CanvasGroup canvasGroup;
        private float elapsed;

        private void OnEnable()
        {
            canvasGroup = GetComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;

            elapsed = 0f;
            continueHint.alpha = 1f;
        }

        private void Update()
        {
            elapsed += Time.unscaledDeltaTime;

            float progress = Mathf.Clamp01(
                elapsed / Mathf.Max(fadeDuration, 0.01f)
            );

            canvasGroup.alpha = Mathf.SmoothStep(
                0f, 1f, progress
            );

            if (progress >= 1f)
            {
                float pulseTime = elapsed - fadeDuration;

                float pulse = (
                    Mathf.Cos(pulseTime * pulseSpeed * Mathf.PI * 2f)
                    + 1f
                ) * 0.5f;

                continueHint.alpha = Mathf.Lerp(
                    Mathf.Max(minimumHintAlpha, 0.8f), 1f, pulse // Never fades out of sight (05/12)
                );
            }
        }

        public void Show(bool byTime)
        {
            defeatIllustration.sprite = byTime
                ? timeUpSprite
                : erasedSprite;

            LastFrame.GameFeel.UIJuice.SetText(defeatTitle, byTime
                ? "<wave a=0.5>¡SE ACABÓ EL TIEMPO!</wave>"
                : "<shake a=0.6>¡BORRADA!</shake>"); // Animated title (Text Animator, moves while paused)

            LastFrame.GameFeel.UIJuice.SetText(narrativeText, byTime
                ? "<wiggle a=0.15>" + "La última puerta se cerró...\ny el estudio quedó en silencio." + "</wiggle>"
                : "<wiggle a=0.15>" + "Borraron sus trazos...\ny el estudio continuó dibujando sin ella." + "</wiggle>"); // Gentle hand-drawn wobble

            narrativeText.color = byTime
                ? timeUpColor
                : erasedColor;

            StyleForReading(); // 05/12, fifth pass

            LastFrame.GameFeel.UIJuice.ContinueHint(continueHint); // Readable footer (05/12)
            RetryChoiceUI.HideButtons(transform); // Hide Edit Mode choice buttons until RetryChoiceUI shows them

            gameObject.SetActive(true);
            LastFrame.GameFeel.UIJuice.Pop(defeatTitle.transform, 1.25f, 0.45f); // Title stamps in (Feel)
        }

        // Replaces the "press any key" footer (retry choice).
        public void SetHint(string message)
        {
            LastFrame.GameFeel.UIJuice.ContinueHint(continueHint, message); // Same readable style
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        // 05/12, fifth pass: the dark brown italic line (default font) sank into the sepia drawing and could not be read.
        // Now: Last Frame font, cream letters with an ink outline over a soft dark band behind the title and the line.
        // The drawing and the layout of the panel are not touched; erasedColor stays in the Inspector but is not used.
        private void StyleForReading()
        {
            var fonts = LastFrame.GameFeel.UIFonts.Get();
            var cream = new Color(1f, 0.95f, 0.82f);
            var ink = new Color32(26, 20, 34, 255);

            if (fonts && fonts.Body) narrativeText.font = fonts.Body;
            narrativeText.fontStyle = FontStyles.Normal;
            narrativeText.fontSize = 40f;
            narrativeText.color = cream;
            narrativeText.lineSpacing = 4f;
            LastFrame.GameFeel.UIJuice.Outline(narrativeText, 0.16f, ink);

            defeatTitle.color = cream;
            LastFrame.GameFeel.UIJuice.Outline(defeatTitle, 0.2f, ink);

            if (transform.Find("Banda de lectura (auto)")) return; // Already built
            var band = new GameObject("Banda de lectura (auto)", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)band.transform;
            rt.SetParent(transform, false);
            rt.SetSiblingIndex(defeatIllustration.transform.GetSiblingIndex() + 1); // Over the drawing, under the texts
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -40f);
            rt.sizeDelta = new Vector2(1500f, 300f);
            var image = band.GetComponent<Image>();
            image.sprite = SoftBand();
            image.color = new Color(0.1f, 0.07f, 0.12f, 0.72f);
            image.raycastTarget = false;
        }

        // A rectangle that fades out toward its edges, so the band has no hard border over the drawing.
        private static Sprite SoftBand()
        {
            const int w = 64, h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SoftBand (auto)" };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fx = Mathf.Clamp01(Mathf.Min(x, w - 1 - x) / (w * 0.22f));
                    float fy = Mathf.Clamp01(Mathf.Min(y, h - 1 - y) / (h * 0.35f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, fx) * Mathf.SmoothStep(0f, 1f, fy)));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        }
    }
}
