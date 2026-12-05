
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

            LastFrame.GameFeel.UIJuice.ContinueHint(continueHint); // Readable footer (05/12)

            gameObject.SetActive(true);
            LastFrame.GameFeel.UIJuice.Pop(defeatTitle.transform, 1.25f, 0.45f); // Title stamps in (Feel)
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }
    }
}
