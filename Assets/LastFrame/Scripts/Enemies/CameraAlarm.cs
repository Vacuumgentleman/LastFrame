using System.Collections; // IEnumerator (alarm wave)
using LastFrame.Core; // DebugRanges, DebugShapes (alarm wave line)
using LastFrame.Player; // PlayerMovement (to find Ollie)
using Senses2026; // ISentry (Senses security cameras)
using UnityEngine; // MonoBehaviour, Vector3

namespace LastFrame.Enemies // Enemy scripts of Last Frame
{
    /// <summary>
    /// Connects a Senses security camera to the guards: when the camera spots Ollie, the closest guards
    /// within the radius walk to where she was ("?"). Without this the camera saw her but nobody came.
    /// Put it on the camera object (the one with the Senses sentry script).
    /// </summary>
    [DisallowMultipleComponent] // One alarm per camera
    public class CameraAlarm : MonoBehaviour // Camera -> guards bridge
    {
        [Tooltip("Guards closer than this (meters) hear the alarm.")]
        [SerializeField] float m_alarmRadius = 15f; // Alarm reach
        [Tooltip("How many guards come at most (the closest ones).")]
        [SerializeField] int m_maxGuards = 2; // Not the whole level at once
        [Tooltip("Seconds between alarms while the camera keeps seeing Ollie (updates where the guards go).")]
        [SerializeField] float m_repeatTime = 2f; // Re-send interval
        [Tooltip("Seconds the camera must keep seeing Ollie before it calls anyone (time to step out of its view).")]
        [SerializeField] float m_confirmTime = 1f; // A glance is not an alarm
        [Tooltip("05/12, fourth pass: cameras detected too slowly. Fraction of the original time they need: scales both the Senses awareness they need and the confirm time (1 = old behaviour).")]
        [SerializeField, Range(0.1f, 1f)] float m_detectionTimeScale = 0.4f; // Faster cameras
        [Tooltip("No alarm while Ollie is still this close to where the level starts (meters). Tests found a P3 camera that watched the spawn point and got her erased before the player touched anything.")]
        [SerializeField] float m_safeStartRadius = 5f; // Spawn safe zone
        [Tooltip("Red light on the camera (optional): dim while watching, bright while it sees Ollie, blinking after an alarm.")]
        [SerializeField] Renderer m_led; // Camera light
        MaterialPropertyBlock m_ledBlock; // Light color without new materials

        ISentry m_sentry; // The Senses camera script
        Transform m_ollie; // Ollie's transform
        TargetSenses m_ollieTarget; // What the camera Senses tracks on Ollie
        Senses m_senses; // The camera's Senses
        Vector3 m_ollieStart; // Where Ollie started the level
        float m_nextAlarmTime; // When the next alarm can be sent
        float m_seenFor; // Seconds of continuous detection
        bool m_wasDetecting; // Detection last frame

        public bool IsRinging => m_wasDetecting; // True while the camera sees Ollie (debug)
        public static event System.Action<CameraAlarm> OnAnyAlarm; // A camera reported Ollie (sound)

        // Remembers where Ollie starts (safe zone).
        void Start()
        {
            var ollie = FindAnyObjectByType<PlayerMovement>(); // Ollie
            if (ollie) { m_ollie = ollie.transform; m_ollieStart = m_ollie.position; m_ollieTarget = ollie.GetComponent<TargetSenses>(); } // Spawn point
            m_senses = ((MonoBehaviour)m_sentry)?.GetComponent<Senses>(); // Camera eyes
        }

        // Finds the camera's sentry script (not an EnemyAI, which is also an ISentry).
        void Awake()
        {
            foreach (var behaviour in GetComponentsInChildren<MonoBehaviour>()) // Scripts on the camera
                if (behaviour is ISentry sentry && !(behaviour is EnemyAI)) { m_sentry = sentry; break; } // First camera sentry
            if (m_sentry == null) Debug.LogWarning($"[CameraAlarm] {name}: no Senses sentry found, the alarm will never ring.", this); // Setup error
        }

        // Sends the alarm as soon as the camera sees Ollie, and again every few seconds while it keeps seeing her.
        void Update()
        {
            if (m_sentry == null) return; // Nothing to read
            // Only Ollie counts: SomethingWasDetected is true for any target the camera sees (also other guards), which sent guards after her when she was not even in view
            bool detecting = ((MonoBehaviour)m_sentry).isActiveAndEnabled && m_senses && m_ollieTarget && m_senses.DidSee(m_ollieTarget, Mathf.Max(1, Mathf.RoundToInt(m_sentry.RequiredAwarness() * m_detectionTimeScale)), out _, out _, out _); // Camera sees her (sooner)
            m_wasDetecting = detecting; // Remember for next frame (debug)
            m_seenFor = detecting ? m_seenFor + Time.deltaTime : 0f; // Continuous sighting
            UpdateLed(detecting); // Red light: dim, bright while it sees her, blinking after an alarm
            if (!detecting || m_seenFor < m_confirmTime * m_detectionTimeScale) return; // Quiet, or only a glance so far
            if (Time.time < m_nextAlarmTime) return; // Already sent recently (also when detection flickers on and off)

            if (!m_ollie) { var ollie = FindAnyObjectByType<PlayerMovement>(); if (ollie) { m_ollie = ollie.transform; m_ollieStart = m_ollie.position; } } // Find Ollie once
            if (!m_ollie) return; // No Ollie in the scene
            if ((m_ollie.position - m_ollieStart).sqrMagnitude < m_safeStartRadius * m_safeStartRadius) return; // Still at the level start
            m_nextAlarmTime = Time.time + m_repeatTime; // Cooldown
            SendAlarm(m_ollie.position); // Call the guards
            OnAnyAlarm?.Invoke(this); // Alarm sound
            StartCoroutine(AlarmWave()); // Show the player she was reported
        }

        // The camera's red light: dim while watching, brighter as it confirms, blinking for a moment after an alarm.
        void UpdateLed(bool seeing)
        {
            if (!m_led) return; // No light model
            if (m_ledBlock == null) m_ledBlock = new MaterialPropertyBlock(); // Reused
            float level = 0.55f; // Idle glow (visible from the top-down camera)
            if (seeing) level = Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(m_seenFor / Mathf.Max(0.01f, m_confirmTime * m_detectionTimeScale))); // Confirming
            if (Time.time < m_nextAlarmTime && m_nextAlarmTime > 0f) level = Mathf.Repeat(Time.time * 6f, 1f) < 0.5f ? 1.3f : 0.35f; // Alarm blink
            Color c = new Color(1f, 0.12f, 0.1f) * level; // Red
            m_ledBlock.SetColor("_BaseColor", c); m_ledBlock.SetColor("_Color", c); m_ledBlock.SetColor("_EmissionColor", c * 2f); // URP Lit / Unlit / emission
            m_led.SetPropertyBlock(m_ledBlock); // Apply without new materials
        }

        // Sends the closest living guards in range to the point.
        void SendAlarm(Vector3 point)
        {
            var guards = FindObjectsByType<EnemyAI>(FindObjectsSortMode.None); // Every enemy brain
            System.Array.Sort(guards, (a, b) => (a.transform.position - point).sqrMagnitude.CompareTo((b.transform.position - point).sqrMagnitude)); // Closest first
            int sent = 0; // Guards called so far
            foreach (var guard in guards) // From closest to farthest
            {
                if (sent >= m_maxGuards) break; // Enough guards
                if (guard.State == EnemyState.Dead) continue; // Erased
                if ((guard.transform.position - point).magnitude > m_alarmRadius) break; // The rest are farther
                guard.HearAlarm(point); // "?" and walk there
                sent++; // Count it
            }
            Debug.Log($"[CameraAlarm] {name} spotted Ollie, {sent} guard(s) called", this); // Debug
        }

        // Red wave from the camera out to the alarm reach, like Ollie's noise waves: "this camera just reported you".
        IEnumerator AlarmWave()
        {
            var line = DebugRanges.CreateLine(transform, "Onda de alarma", 0.12f); // Runtime line
            line.transform.SetParent(null, true); // Not under the camera: it turns while sweeping and would tilt the circle
            line.loop = true; // Closed circle
            Vector3 center = new Vector3(transform.position.x, 0.05f, transform.position.z); // On the floor below the camera
            const float duration = 0.9f; // Seconds
            for (float t = 0f; t < duration; t += Time.deltaTime) // Grow and fade
            {
                float k = t / duration; // 0..1
                line.startColor = line.endColor = new Color(1f, 0.2f, 0.2f, 1f - k); // Alarm red, fading
                DebugShapes.Circle(line, center, Mathf.Lerp(0.5f, m_alarmRadius, 1f - (1f - k) * (1f - k)), 72); // Fast start, soft stop
                yield return null; // Next frame
            }
            Destroy(line.gameObject); // Done
        }

        // Shows the alarm reach in the Scene view.
        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.6f); // Alarm red
            Gizmos.DrawWireSphere(transform.position, m_alarmRadius); // Reach
        }
    }
}
