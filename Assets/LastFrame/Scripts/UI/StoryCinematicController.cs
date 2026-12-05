using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using LastFrame.Core;

namespace LastFrame.UI
{
    [DisallowMultipleComponent]
    public class StoryCinematicController : MonoBehaviour
    {
        [System.Serializable]
        public class StoryFrame
        {
            public Sprite illustration;

            [TextArea(2, 4)]
            public string narrative;

            [Min(0f)]
            public float duration = 5f;
        }

        [Header("UI References")]
        [SerializeField] private CanvasGroup storyGroup;
        [SerializeField] private Image storyIllustration;
        [SerializeField] private TMP_Text storyText;
        [SerializeField] private TMP_Text continueHint;

        [Header("Story")]
        [SerializeField] private StoryFrame[] frames;
        [SerializeField] private float fadeDuration = 0.7f;
        [SerializeField] private string nextScene;

        [Header("Optional Final Screen")]
        [SerializeField] private GameObject finalScreen;
        [SerializeField] private TMP_Text onAirLabel;
        [SerializeField] private TMP_Text recoveredTapesLabel;
        [SerializeField] private TMP_Text finalContinueHint;

        [Header("Final Screen Animation")]
        [SerializeField] private float pulseSpeed = 1.5f;
        [SerializeField] private float minimumAlpha = 0.55f;

        private bool canContinue;
        private bool isLeaving;
        private bool showingFinalScreen;

        private void Start()
        {
            storyGroup.alpha = 0f;
            continueHint.gameObject.SetActive(false);

            if (finalScreen != null)
                finalScreen.SetActive(false);

            StartCoroutine(PlayStory());
        }

        private void Update()
        {
            if (showingFinalScreen && onAirLabel != null)
            {
                float pulse =
                    (Mathf.Sin(Time.unscaledTime * pulseSpeed) + 1f) / 2f;

                onAirLabel.alpha =
                    Mathf.Lerp(minimumAlpha, 1f, pulse);
            }

            if (!canContinue || isLeaving) return;

            if (PlaceholderUI.AnyPressed())
            {
                StartCoroutine(FinishStory());
            }
        }

        private IEnumerator PlayStory()
        {
            for (int i = 0; i < frames.Length; i++)
            {
                storyIllustration.sprite =
                    frames[i].illustration;

                storyText.text =
                    frames[i].narrative;

                yield return Fade(0f, 1f);

                yield return new WaitForSecondsRealtime(
                    frames[i].duration
                );

                if (i < frames.Length - 1)
                {
                    yield return Fade(1f, 0f);
                }
            }

            if (finalScreen != null)
            {
                yield return Fade(1f, 0f);

                storyIllustration.gameObject.SetActive(false);
                storyText.transform.parent.gameObject.SetActive(false);

                if (recoveredTapesLabel != null)
                {
                    recoveredTapesLabel.text =
                        $"Cintas recuperadas: {SetFlow.LastRunTapes}/5";
                }

                if (finalContinueHint != null)
                    finalContinueHint.gameObject.SetActive(false);

                finalScreen.SetActive(true);
                showingFinalScreen = true;

                yield return Fade(0f, 1f);

                yield return new WaitForSecondsRealtime(1.2f);

                if (finalContinueHint != null)
                    finalContinueHint.gameObject.SetActive(true);
            }
            else
            {
                continueHint.gameObject.SetActive(true);
            }

            canContinue = true;
        }

        private IEnumerator Fade(float from, float to)
        {
            float elapsed = 0f;

            while (elapsed < fadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;

                float progress = Mathf.Clamp01(
                    elapsed / fadeDuration
                );

                storyGroup.alpha = Mathf.SmoothStep(
                    from, to, progress
                );

                yield return null;
            }

            storyGroup.alpha = to;
        }

        private IEnumerator FinishStory()
        {
            isLeaving = true;
            canContinue = false;

            yield return Fade(1f, 0f);

            SceneManager.LoadScene(nextScene);
        }
    }
}