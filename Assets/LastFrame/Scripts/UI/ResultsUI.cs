
using UnityEngine;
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

        [Header("Rank")]
        [SerializeField] private GameObject rankContainer;
        [SerializeField] private TMP_Text rankValue;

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

            gameObject.SetActive(true);
            LastFrame.GameFeel.UIJuice.Pop(timeValue.transform); LastFrame.GameFeel.UIJuice.Pop(detectionValue.transform); LastFrame.GameFeel.UIJuice.Pop(enemiesValue.transform); // Numbers stamp in (Feel)
            if (hasRank) LastFrame.GameFeel.UIJuice.Pop(rankValue.transform, 1.4f, 0.55f); // Rank stamp
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }
    }
}
