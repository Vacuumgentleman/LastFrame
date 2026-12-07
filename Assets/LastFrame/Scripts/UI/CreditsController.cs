
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using LastFrame.Core;

namespace LastFrame.UI
{
    public class CreditsController : MonoBehaviour
    {
        [Header("Credits References")]
        [SerializeField] private CanvasGroup creditsGroup;
        [SerializeField] private GameObject filmFrame;
        [SerializeField] private RectTransform creditsViewport;
        [SerializeField] private RectTransform creditsContent;

        [Header("Memorial References")]
        [SerializeField] private CanvasGroup memorialGroup;
        [SerializeField] private GameObject memorialContinueHint;

        [Header("Animation Settings")]
        [SerializeField] private float scrollSpeed = 85f;
        [SerializeField] private float fadeDuration = 1.5f;
        [SerializeField] private float memorialDelay = 5f;

        private bool canContinue;
        private bool isLeaving;

        private void Start()
        {
            creditsGroup.alpha = 0f;

            memorialGroup.gameObject.SetActive(false);
            memorialContinueHint.SetActive(false);

            creditsContent.anchoredPosition = Vector2.zero;

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(
                creditsContent
            );

            StartCoroutine(PlayCredits());
        }

        private void Update()
        {
            if (!canContinue || isLeaving)
                return;

            if (PlaceholderUI.AnyPressed())
            {
                StartCoroutine(ReturnToMenu());
            }
        }

        private IEnumerator PlayCredits()
        {
            yield return Fade(creditsGroup, 0f, 1f);

            float endPosition =
                creditsContent.rect.height +
                creditsViewport.rect.height;

            while (creditsContent.anchoredPosition.y < endPosition)
            {
                creditsContent.anchoredPosition +=
                    Vector2.up * scrollSpeed * Time.unscaledDeltaTime;

                yield return null;
            }

            yield return Fade(creditsGroup, 1f, 0f);

            filmFrame.SetActive(false);
            creditsViewport.gameObject.SetActive(false);

            memorialGroup.alpha = 0f;
            memorialGroup.gameObject.SetActive(true);

            creditsGroup.alpha = 1f;

            yield return Fade(memorialGroup, 0f, 1f);

            yield return new WaitForSecondsRealtime(
                memorialDelay
            );

            memorialContinueHint.SetActive(true);
            canContinue = true;
        }

        private IEnumerator Fade(
            CanvasGroup group,
            float from,
            float to)
        {
            float elapsed = 0f;
            float duration = Mathf.Max(0.01f, fadeDuration);

            group.alpha = from;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;

                float progress = Mathf.Clamp01(
                    elapsed / duration
                );

                group.alpha = Mathf.SmoothStep(
                    from, to, progress
                );

                yield return null;
            }

            group.alpha = to;
        }

        private IEnumerator ReturnToMenu()
        {
            isLeaving = true;
            canContinue = false;

            yield return Fade(creditsGroup, 1f, 0f);

            SceneManager.LoadScene(SetFlow.MainMenu);
        }
    }
}
