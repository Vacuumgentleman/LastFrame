
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastFrame.UI
{
    public class VolumeSliderUI : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private Slider slider;
        [SerializeField] private TMP_Text percentageText;

        private void OnEnable()
        {
            if (slider == null) return;

            slider.onValueChanged.AddListener(UpdatePercentage);
            UpdatePercentage(slider.value);
        }

        private void OnDisable()
        {
            if (slider != null)
                slider.onValueChanged.RemoveListener(UpdatePercentage);
        }

        private void UpdatePercentage(float value)
        {
            if (percentageText != null)
                percentageText.text = $"{Mathf.RoundToInt(value)}%";
        }
    }
}
