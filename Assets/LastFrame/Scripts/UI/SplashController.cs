
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using LastFrame.Core;

namespace LastFrame.UI
{
    [DisallowMultipleComponent]
    public class SplashController : MonoBehaviour
    {
        [Header("UI")]
        [SerializeField] private CanvasGroup splashGroup;
        [SerializeField] private TMP_Text startHint;
        [SerializeField] private Image startUnderline;

        [Header("Animation")]
        [SerializeField] private float fadeInDuration = 1f;
        [SerializeField] private float hintFadeDuration = 0.6f;
        [SerializeField] private float underlineDuration = 0.9f;
        [SerializeField] private float fadeOutDuration = 1f;

        [Header("Hint Pulse")]
        [SerializeField] private float pulseSpeed = 0.7f;

        [Range(0f, 1f)]
        [SerializeField] private float minimumAlpha = 0.45f;

        private bool isReady;
        private bool isLeaving;
        private float pulseTime;

        private void Start()
        {
            splashGroup.alpha = 0f;
            startHint.alpha = 0f;
            startUnderline.fillAmount = 0f;

            StartCoroutine(PlaySplash());
        }

        private void Update()
        {
            if (!isReady || isLeaving) return;

            AnimateHint();

            bool keyboardPressed =
                Keyboard.current != null &&
                Keyboard.current.anyKey.wasPressedThisFrame;

            bool mousePressed =
                Mouse.current != null &&
                Mouse.current.leftButton.wasPressedThisFrame;

            bool gamepadPressed =
                Gamepad.current != null &&
                (Gamepad.current.buttonSouth.wasPressedThisFrame ||
                 Gamepad.current.startButton.wasPressedThisFrame);

            if (keyboardPressed || mousePressed || gamepadPressed)
            {
                isLeaving = true;
                StartCoroutine(GoToMenu());
            }
        }

        private IEnumerator PlaySplash()
        {
            yield return Fade(0f, 1f, fadeInDuration);

            float elapsed = 0f;

            while (elapsed < hintFadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;

                float progress = Mathf.Clamp01(
                    elapsed / hintFadeDuration
                );

                startHint.alpha = Mathf.SmoothStep(
                    0f, 1f, progress
                );

                yield return null;
            }

            startHint.alpha = 1f;

            elapsed = 0f;

            while (elapsed < underlineDuration)
            {
                elapsed += Time.unscaledDeltaTime;

                float progress = Mathf.Clamp01(
                    elapsed / underlineDuration
                );

                startUnderline.fillAmount = Mathf.SmoothStep(
                    0f, 1f, progress
                );

                yield return null;
            }

            startUnderline.fillAmount = 1f;

            pulseTime = 0f;
            isReady = true;
        }

        private void AnimateHint()
        {
            pulseTime += Time.unscaledDeltaTime;

            float wave = (
                Mathf.Cos(pulseTime * pulseSpeed * Mathf.PI * 2f)
                + 1f
            ) * 0.5f;

            startHint.alpha = Mathf.Lerp(
                minimumAlpha, 1f, wave
            );
        }

        private IEnumerator Fade(float from, float to, float duration)
        {
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;

                float progress = Mathf.Clamp01(
                    elapsed / duration
                );

                splashGroup.alpha = Mathf.SmoothStep(
                    from, to, progress
                );

                yield return null;
            }

            splashGroup.alpha = to;
        }

        private IEnumerator GoToMenu()
        {
            isReady = false;

            yield return Fade(
                splashGroup.alpha, 0f, fadeOutDuration
            );

            SceneManager.LoadScene(SetFlow.MainMenu);
        }
    }
}
