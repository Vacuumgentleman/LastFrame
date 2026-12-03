
using System.Collections;
using UnityEngine;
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

        [Header("Animation")]
        [SerializeField] private float fadeInDuration = 1f;
        [SerializeField] private float holdDuration = 2f;
        [SerializeField] private float fadeOutDuration = 1f;

        private bool isLeaving;

        private void Start()
        {
            splashGroup.alpha = 0f;
            StartCoroutine(PlaySplash());
        }

        private void Update()
        {
            if (isLeaving) return;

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
                GoToMenu();
            }
        }

        private IEnumerator PlaySplash()
        {
            yield return Fade(0f, 1f, fadeInDuration);

            yield return new WaitForSecondsRealtime(holdDuration);

            yield return Fade(1f, 0f, fadeOutDuration);

            GoToMenu();
        }

        private IEnumerator Fade(float from, float to, float duration)
        {
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;

                float progress = Mathf.Clamp01(elapsed / duration);

                splashGroup.alpha = Mathf.SmoothStep(
                    from, to, progress
                );

                yield return null;
            }

            splashGroup.alpha = to;
        }

        private void GoToMenu()
        {
            if (isLeaving) return;

            isLeaving = true;

            StopAllCoroutines();

            SceneManager.LoadScene(SetFlow.MainMenu);
        }
    }
}
