
using LastFrame.Core;
using TMPro;
using UnityEngine;

namespace LastFrame.UI
{
    [DisallowMultipleComponent]
    public class TimerHUD : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private GameObject timerPanel;
        [SerializeField] private TMP_Text timerLabel;

        [Header("Timer Colors")]
        [SerializeField]
        private Color normalColor =
            new Color32(241, 223, 192, 255);

        [SerializeField]
        private Color warningColor =
            new Color32(230, 108, 96, 255);

        [SerializeField]
        private Color criticalColor =
            new Color32(255, 81, 72, 255);

        [Header("Critical Animation")]
        [SerializeField] private float criticalSeconds = 10f;
        [SerializeField] private float pulseSpeed = 2f;
        [SerializeField] private float pulseAmount = 0.06f;

        private SetTimer timer;
        private Vector3 originalScale;

        private void Start()
        {
            if (!timerPanel || !timerLabel)
                return;

            originalScale = timerLabel.transform.localScale;

            timer = FindFirstObjectByType<SetTimer>();

            timerPanel.SetActive(timer != null);

            if (timer == null)
                return;

            timer.OnTick += RefreshTimer;
            timer.OnTimeUp += HandleTimeUp;
        }

        private void RefreshTimer(float seconds)
        {
            int total = Mathf.CeilToInt(seconds);

            timerLabel.text =
                $"<mspace=0.62em>{total / 60:00}:{total % 60:00}</mspace>";

            // Critical state
            if (seconds <= criticalSeconds)
            {
                timerLabel.color = criticalColor;
            }
            // Warning state
            else if (timer.IsWarning)
            {
                timerLabel.color = warningColor;
            }
            // Normal state
            else
            {
                timerLabel.color = normalColor;
            }

            // Critical pulse
            if (seconds <= criticalSeconds && seconds > 0f)
            {
                float pulse = 1f + Mathf.Sin(
                    Time.time * pulseSpeed * Mathf.PI * 2f
                ) * pulseAmount;

                timerLabel.transform.localScale =
                    originalScale * pulse;
            }
            else
            {
                timerLabel.transform.localScale = originalScale;
            }
        }

        private void HandleTimeUp()
        {
            RefreshTimer(0f);
        }

        private void OnDestroy()
        {
            if (timer != null)
            {
                timer.OnTick -= RefreshTimer;
                timer.OnTimeUp -= HandleTimeUp;
            }
        }
    }
}
