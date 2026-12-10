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

        [Header("Skip (05/12)")]
        [SerializeField] private float skipHoldSeconds = 1.2f; // Hold Space this long to skip the whole intro
        private TMP_Text skipHint; // "Mantén Espacio para saltar" with a progress bar
        private float skipHeld; // Seconds held

        [Header("Optional Final Screen")] // From Lau-UI2 (05/12)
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

            skipHint = Instantiate(continueHint, continueHint.transform.parent); // Same look as the continue hint
            skipHint.name = "SkipHint";
            skipHint.gameObject.SetActive(true);
            var root = skipHint.canvas ? skipHint.canvas.rootCanvas.transform : skipHint.transform.parent; // 05/12: it sat under the bottom edge, off screen
            skipHint.transform.SetParent(root, false);
            var rt = skipHint.rectTransform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f); // Top right corner
            rt.sizeDelta = new Vector2(720f, 60f); rt.anchoredPosition = new Vector2(-36f, -28f);
            skipHint.alignment = TextAlignmentOptions.Right; skipHint.enableAutoSizing = false; skipHint.fontSize = 30f;
            StyleTexts(); // Readable subtitles and hints (05/12)
            UpdateSkipHint();

            StartCoroutine(PlayStory());
        }

        private void Update()
        {
            if (showingFinalScreen && onAirLabel != null)
            {
                float pulse = (Mathf.Sin(Time.unscaledTime * pulseSpeed) + 1f) / 2f;
                onAirLabel.alpha = Mathf.Lerp(minimumAlpha, 1f, pulse);
            }

            if (isLeaving) return;

            bool holding = UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.spaceKey.isPressed; // Hold Space
            skipHeld = holding ? skipHeld + Time.unscaledDeltaTime : Mathf.Max(0f, skipHeld - Time.unscaledDeltaTime * 2f); // Fills, drains when released
            UpdateSkipHint();
            if (skipHeld >= skipHoldSeconds) { StopAllCoroutines(); StartCoroutine(FinishStory()); return; } // Skip the whole intro

            if (!canContinue) return;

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

                LastFrame.GameFeel.UIJuice.SetText(storyText, Subtitle(frames[i].narrative)); // Styled subtitle (05/12)
                if (!string.IsNullOrEmpty(frames[i].narrative) && LastFrame.Audio.GameAudio.Instance) LastFrame.Audio.GameAudio.Instance.Play(LastFrame.Audio.SoundIds.NextText); // Next text sound (09/12)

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
                    recoveredTapesLabel.text = $"Cintas recuperadas: {SetFlow.LastRunTapes}/5";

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

        // Intro subtitles (05/12): Last Frame font, bigger, warm cream with an ink outline; the hints match.
        private void StyleTexts()
        {
            var fonts = LastFrame.GameFeel.UIFonts.Get();
            if (fonts && fonts.Body) { storyText.font = fonts.Body; skipHint.font = fonts.Body; }
            storyText.fontStyle = FontStyles.Normal;
            storyText.fontSize = Mathf.Max(storyText.fontSize, 44f);
            storyText.color = new Color(1f, 0.95f, 0.85f);
            LastFrame.GameFeel.UIJuice.Outline(storyText, 0.22f, new Color32(30, 18, 34, 255));
            storyText.lineSpacing = 6f;
            skipHint.fontStyle = FontStyles.Bold; skipHint.color = new Color(1f, 0.95f, 0.85f);
            LastFrame.GameFeel.UIJuice.Outline(skipHint, 0.25f, new Color32(30, 18, 34, 255));
            LastFrame.GameFeel.UIJuice.ContinueHint(continueHint);
            LiftSubtitles();
        }

        // 05/12, fifth pass: the subtitle sat at the bottom edge and the bigger "Pulsa cualquier tecla" footer ran into it.
        // The dark band grows and the line moves up, leaving the footer its own row at the bottom.
        private void LiftSubtitles()
        {
            var band = storyText.transform.parent as RectTransform;
            if (band && band.name == "SubtitleBackground" && band.sizeDelta.y < 260f) band.sizeDelta = new Vector2(band.sizeDelta.x, 260f);
            var line = (RectTransform)storyText.transform;
            line.anchoredPosition = new Vector2(line.anchoredPosition.x, 30f); // Above the band centre, clear of the footer
            line.sizeDelta = new Vector2(line.sizeDelta.x, Mathf.Max(line.sizeDelta.y, 150f));
            var hint = (RectTransform)continueHint.transform;
            hint.sizeDelta = new Vector2(Mathf.Max(hint.sizeDelta.x, 1400f), 60f);
            hint.anchoredPosition = new Vector2(hint.anchoredPosition.x, 42f);
        }

        // Gentle hand-drawn wobble, Ollie in gold.
        private static string Subtitle(string narrative)
        {
            if (string.IsNullOrEmpty(narrative)) return "";
            return "<wiggle a=0.06>" + narrative.Replace("Ollie", "<color=#F2C14E>Ollie</color>") + "</wiggle>";
        }

        private void UpdateSkipHint()
        {
            if (!skipHint) return;
            int filled = Mathf.RoundToInt(Mathf.Clamp01(skipHeld / skipHoldSeconds) * 10f); // 0-10 blocks
            skipHint.text = "Mantén <b>Espacio</b> para saltar  <color=#F2C14E>" + new string((char)0x25A0, filled) + "</color><alpha=#55>" + new string((char)0x25A0, 10 - filled);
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