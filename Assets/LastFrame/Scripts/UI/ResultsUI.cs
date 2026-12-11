
using System.Collections; // 09/12: animated results of each set
using UnityEngine;
using UnityEngine.InputSystem; // Skip the animation with any key
using TMPro;

namespace LastFrame.UI
{
    [DisallowMultipleComponent]
    public class ResultsUI : MonoBehaviour
    {
        [Header("Statistics")]
        [SerializeField] private TMP_Text timeValue;
        [SerializeField] private TMP_Text detectionValue;
        [SerializeField] private TMP_Text enemiesValue;
        [SerializeField] private TMP_Text heartsLabel; // Editable hearts label in prefab
        [SerializeField] private TMP_Text heartsValue; // Editable hearts value in prefab

        [Header("Rank")]
        [SerializeField] private GameObject rankContainer;
        [SerializeField] private TMP_Text rankValue;
        [SerializeField] private TMP_Text rankLine; // Editable rank subtitle in prefab

        [Header("Continue")]
        [SerializeField] private TMP_Text continueHint;

        public void Show(
            float survived,
            int timesDetected,
            int enemiesErased,
            string rank = null)
        {
            int minutes = Mathf.FloorToInt(survived / 60f);
            int seconds = Mathf.FloorToInt(survived % 60f);

            timeValue.text = $"{minutes:00}:{seconds:00}";
            detectionValue.text = timesDetected.ToString();
            enemiesValue.text = enemiesErased.ToString();

            bool hasRank = !string.IsNullOrEmpty(rank);

            LastFrame.GameFeel.UIJuice.SetText(rankValue, hasRank ? "<bounce>" + rank + "</bounce>" : "");
            rankContainer.SetActive(hasRank);

            LastFrame.GameFeel.UIJuice.ContinueHint(continueHint); // Readable footer (05/12)
            RetryChoiceUI.HideButtons(Card); // Hide Edit Mode choice buttons in legacy Show

            gameObject.SetActive(true);
            LastFrame.GameFeel.UIJuice.Pop(timeValue.transform); LastFrame.GameFeel.UIJuice.Pop(detectionValue.transform); LastFrame.GameFeel.UIJuice.Pop(enemiesValue.transform); // Numbers stamp in (Feel)
            if (hasRank) LastFrame.GameFeel.UIJuice.Pop(rankValue.transform, 1.4f, 0.55f); // Rank stamp
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        // ---------- 09/12: results at the end of each set, one line at a time ----------

        static readonly Color k_perfect = new Color(0.16f, 0.5f, 0.24f); // A perfect zero (green ink)
        Color m_valueColor; // Colour of the numbers in the prefab
        bool m_hasValueColor; // Value colour cached once

        TMP_Text m_heartsLabel, m_heartsValue, m_rankLine; // Bound from prefab or spawned as fallback
        bool m_usesPrefabLayout; // True when rows are laid out in Edit Mode
        float m_hintSize = -1f; // Footer size in the prefab
        bool m_skip; // The player wants it all at once

        /// <summary>The card the buttons go on.</summary>
        public RectTransform Card => rankContainer ? (RectTransform)rankContainer.transform.parent : (RectTransform)transform;

        /// <summary>Writes the footer (retries left). With a height, it moves there (above the buttons).</summary>
        public void SetHint(string message, float y = -1f)
        {
            LastFrame.GameFeel.UIJuice.ContinueHint(continueHint, message); // Same readable style
            if (m_hintSize < 0f) m_hintSize = continueHint.fontSize; // Prefab size
            continueHint.fontSize = y >= 0f && y != 120f ? m_hintSize * 0.85f : m_hintSize; // A bit smaller over the buttons
            if (y >= 0f) continueHint.rectTransform.anchoredPosition = new Vector2(continueHint.rectTransform.anchoredPosition.x, y); // Place
        }

        /// <summary>Plays the results of a finished set: each line comes in and counts up, then the rank stamps in (real time, skippable).</summary>
        public IEnumerator PlaySet(string title, float time, int detected, int erased, int heartsLost, bool erasedCounts, string rank, string rankLine)
        {
            BuildExtras(); // Hearts row and the rank line
            RetryChoiceUI.HideButtons(Card); // Hide Edit Mode choice buttons until animation finishes
            gameObject.SetActive(true); // Show the panel
            var group = GetComponent<CanvasGroup>(); if (group) { group.alpha = 0f; group.interactable = true; group.blocksRaycasts = true; } // Fades in
            var titleText = Card.Find("ResultsTitle")?.GetComponent<TMP_Text>(); // Big title
            if (titleText) LastFrame.GameFeel.UIJuice.SetText(titleText, title); // "SET 2 SUPERADO"
            var rows = new[] { (Label(timeValue), timeValue), (Label(detectionValue), detectionValue), (Label(enemiesValue), enemiesValue), (m_heartsLabel, m_heartsValue) }; // Top to bottom
            for (int i = 0; i < rows.Length; i++) { if (!m_usesPrefabLayout) Place(rows[i].Item1, rows[i].Item2, 135f - i * 90f); Fade(rows[i].Item1, 0f); Fade(rows[i].Item2, 0f); } // Hidden; keep Edit Mode positions when authored in prefab
            if (Label(enemiesValue)) LastFrame.GameFeel.UIJuice.SetText(Label(enemiesValue), erasedCounts ? "Enemigos borrados" : "Enemigos borrados <size=60%>(no cuenta)</size>"); // The tutorial and the boss gate ask for it
            rankContainer.SetActive(false); if (m_rankLine) Fade(m_rankLine, 0f); // Later
            SetHint(""); // Buttons come later
            m_skip = false; float skipAfter = Time.unscaledTime + 0.4f; // The key that opened the door does not skip

            for (float t = 0f; t < 0.25f && !Skip(skipAfter); t += Time.unscaledDeltaTime) { if (group) group.alpha = t / 0.25f; yield return null; } // Panel fades in
            if (group) group.alpha = 1f;
            if (titleText) LastFrame.GameFeel.UIJuice.Pop(titleText.transform, 1.2f, 0.4f); // Title stamps in
            yield return Wait(0.35f, skipAfter);

            int minutes = Mathf.FloorToInt(time / 60f), seconds = Mathf.FloorToInt(time % 60f); // mm:ss
            yield return Row(rows[0].Item1, timeValue, 0, $"{minutes:00}:{seconds:00}", false, skipAfter); // Time (shown, does not count)
            yield return Row(rows[1].Item1, detectionValue, detected, null, true, skipAfter); // Seen
            yield return Row(rows[2].Item1, enemiesValue, erased, null, erasedCounts, skipAfter); // Erased
            yield return Row(m_heartsLabel, m_heartsValue, heartsLost, null, true, skipAfter); // Hearts lost
            yield return Wait(0.35f, skipAfter);

            rankContainer.SetActive(true); // The stamp
            rankValue.text = rank; // Letter
            var stamp = rankContainer.transform; // Stamp root
            for (float t = 0f; t < 0.18f && !Skip(skipAfter); t += Time.unscaledDeltaTime) { stamp.localScale = Vector3.one * Mathf.Lerp(2.4f, 1f, t / 0.18f); yield return null; } // Falls onto the card
            stamp.localScale = Vector3.one; // Rest
            LastFrame.GameFeel.UIJuice.Pop(stamp, 1.15f, 0.35f); // Bounce
            if (LastFrame.Audio.GameAudio.Instance) LastFrame.Audio.GameAudio.Instance.Play(LastFrame.Audio.SoundIds.BossPhase, null, 0.8f, 1.2f); // Thud
            if (m_rankLine) { LastFrame.GameFeel.UIJuice.SetText(m_rankLine, rankLine); Fade(m_rankLine, 1f); LastFrame.GameFeel.UIJuice.Pop(m_rankLine.transform); } // "Fantasma del estudio"
            yield return Wait(0.3f, 0f);
        }

        // One line: the label slides in, then the number counts up with a tick.
        IEnumerator Row(TMP_Text label, TMP_Text value, int number, string text, bool counts, float skipAfter)
        {
            if (!label || !value) yield break; // Missing in the prefab
            Vector2 rest = label.rectTransform.anchoredPosition; // Final place
            for (float t = 0f; t < 0.22f && !Skip(skipAfter); t += Time.unscaledDeltaTime) { float k = 1f - (1f - t / 0.22f) * (1f - t / 0.22f); label.rectTransform.anchoredPosition = rest + Vector2.left * 60f * (1f - k); Fade(label, k); yield return null; } // Slides in
            label.rectTransform.anchoredPosition = rest; Fade(label, 1f); // In place
            value.color = counts && text == null && number == 0 ? k_perfect : m_valueColor; Fade(value, 1f); // Green for a perfect zero
            if (text != null) value.text = text; // Time
            else for (int n = 0; n <= number; n++) // Counts up
            {
                value.text = n.ToString(); // Number
                if (n > 0 && LastFrame.Audio.GameAudio.Instance) LastFrame.Audio.GameAudio.Instance.Play(LastFrame.Audio.SoundIds.UiClick, null, 0.6f, 1f + n * 0.06f); // Tick
                if (n < number) yield return Wait(Mathf.Min(0.12f, 0.6f / number), skipAfter); // Faster with big numbers
            }
            LastFrame.GameFeel.UIJuice.Pop(value.transform); // Stamp
            yield return Wait(0.25f, skipAfter);
        }

        // The label that goes with a value (same row in the prefab).
        TMP_Text Label(TMP_Text value)
        {
            if (!value) return null; // Missing
            if (value == timeValue) return value.transform.parent.Find("TimeLabel")?.GetComponent<TMP_Text>(); // Time
            if (value == detectionValue) return value.transform.parent.Find("DetectionLabel")?.GetComponent<TMP_Text>(); // Seen
            if (value == enemiesValue) return value.transform.parent.Find("EnemiesLabel")?.GetComponent<TMP_Text>(); // Erased
            return null;
        }

        // Puts a row at a height in the stats box.
        static void Place(TMP_Text label, TMP_Text value, float y)
        {
            if (label) label.rectTransform.anchoredPosition = new Vector2(label.rectTransform.anchoredPosition.x, y); // Label
            if (value) value.rectTransform.anchoredPosition = new Vector2(value.rectTransform.anchoredPosition.x, y); // Value
        }

        // Binds the editable hearts row and rank line from the prefab, or clones them at runtime as fallback.
        void BuildExtras()
        {
            if (!m_hasValueColor && enemiesValue) { m_valueColor = enemiesValue.color; m_hasValueColor = true; } // Laura's colour
            if (m_heartsValue) return; // Already bound or built

            var statsParent = enemiesValue ? enemiesValue.transform.parent : null; // Stats container
            m_heartsLabel = heartsLabel ? heartsLabel : statsParent ? statsParent.Find("HeartsLabel")?.GetComponent<TMP_Text>() : null; // Prefab hearts label
            m_heartsValue = heartsValue ? heartsValue : statsParent ? statsParent.Find("HeartsValue")?.GetComponent<TMP_Text>() : null; // Prefab hearts value
            m_rankLine = rankLine ? rankLine : (rankContainer && rankContainer.transform.parent ? rankContainer.transform.parent.Find("RankLine")?.GetComponent<TMP_Text>() : null); // Prefab rank line
            m_usesPrefabLayout = m_heartsValue != null; // Respect Edit Mode layout when authored in prefab

            var enemiesLabel = Label(enemiesValue); // Row to copy if missing
            if (!m_heartsLabel && enemiesLabel) { m_heartsLabel = Instantiate(enemiesLabel, enemiesLabel.transform.parent); m_heartsLabel.name = "HeartsLabel"; m_heartsLabel.text = "Corazones perdidos"; } // Fallback label
            if (!m_heartsValue && enemiesValue) { m_heartsValue = Instantiate(enemiesValue, enemiesValue.transform.parent); m_heartsValue.name = "HeartsValue"; } // Fallback value
            if (!m_rankLine && rankContainer) // Fallback rank line under stamp
            {
                m_rankLine = Instantiate(enemiesLabel ? enemiesLabel : enemiesValue, rankContainer.transform.parent); m_rankLine.name = "RankLine"; // Under the stamp
                var rt = m_rankLine.rectTransform; var rankRt = (RectTransform)rankContainer.transform; // Places
                rt.anchorMin = rt.anchorMax = rankRt.anchorMin; rt.sizeDelta = new Vector2(460f, 50f); rt.anchoredPosition = rankRt.anchoredPosition + new Vector2(0f, -175f); // Under the rank
                m_rankLine.alignment = TextAlignmentOptions.Center; m_rankLine.fontSize = 30f; // Same ink as the labels
            }
        }

        // Shows or hides a text without touching its colour.
        static void Fade(TMP_Text text, float alpha) { if (text) text.alpha = alpha; }

        // Waits in real time, or less if the player skips.
        IEnumerator Wait(float seconds, float skipAfter)
        {
            for (float t = 0f; t < seconds && !Skip(skipAfter); t += Time.unscaledDeltaTime) yield return null;
        }

        // True from the moment the player presses something (after a short delay): the rest plays at once.
        bool Skip(float after)
        {
            if (m_skip) return true; // Already skipping
            if (Time.unscaledTime < after) return false; // Too soon
            bool pressed = (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame); // Any key
            if (pressed) m_skip = true; // From now on
            return m_skip;
        }
    }
}
