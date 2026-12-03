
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

            rankValue.text = hasRank ? rank : "";
            rankContainer.SetActive(hasRank);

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
