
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
                    minimumHintAlpha, 1f, pulse
                );
            }
        }

        public void Show(bool byTime)
        {
            defeatIllustration.sprite = byTime
                ? timeUpSprite
                : erasedSprite;

            defeatTitle.text = byTime
                ? "SE ACABÓ EL TIEMPO"
                : "BORRADA";

            narrativeText.text = byTime
                ? "La última puerta se cerró...\ny el estudio quedó en silencio."
                : "Borraron sus trazos...\ny el estudio continuó dibujando sin ella.";

            narrativeText.color = byTime
                ? timeUpColor
                : erasedColor;

            continueHint.text =
                "Pulsa cualquier tecla para continuar";

            gameObject.SetActive(true);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }
    }
}
