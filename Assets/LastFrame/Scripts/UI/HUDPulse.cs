using System.Collections;
using UnityEngine;

namespace LastFrame.UI
{
    [DisallowMultipleComponent]
    public class HUDPulse : MonoBehaviour
    {
        [Header("Pulse Settings")]
        [SerializeField, Min(1f)] float m_pulseScale = 1.2f;
        [SerializeField, Min(0.01f)] float m_duration = 0.3f;

        Vector3 m_originalScale;
        Coroutine m_pulseRoutine;

        void Awake()
        {
            m_originalScale = transform.localScale;
        }

        public void Play()
        {
            if (!isActiveAndEnabled) return;

            if (m_pulseRoutine != null)
                StopCoroutine(m_pulseRoutine);

            transform.localScale = m_originalScale;

            m_pulseRoutine = StartCoroutine(AnimatePulse());
        }

        IEnumerator AnimatePulse()
        {
            float elapsed = 0f;

            while (elapsed < m_duration)
            {
                elapsed += Time.unscaledDeltaTime;

                float progress = Mathf.Clamp01(
                    elapsed / m_duration
                );

                float pulse = Mathf.Sin(progress * Mathf.PI);

                float scale = Mathf.Lerp(
                    1f, m_pulseScale, pulse
                );

                transform.localScale = m_originalScale * scale;

                yield return null;
            }

            transform.localScale = m_originalScale;
            m_pulseRoutine = null;
        }

        void OnDisable()
        {
            if (m_pulseRoutine != null)
                StopCoroutine(m_pulseRoutine);

            m_pulseRoutine = null;
            transform.localScale = m_originalScale;
        }
    }
}