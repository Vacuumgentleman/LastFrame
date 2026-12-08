using System.Reflection; // FieldInfo
using Senses2026; // SentryCamera
using UnityEngine; // MonoBehaviour

namespace LastFrame.Enemies // Enemy scripts of Last Frame
{
    /// <summary>
    /// Smooth sweep for the security cameras (08/12): they slow down near each side, wait a moment and come back.
    /// The Senses kit turns them at one speed and changes side at once; this only tells it how fast to turn (the kit is not edited).
    /// While the camera sees Ollie it turns at its normal speed, so it is as hard to escape as before.
    /// </summary>
    [RequireComponent(typeof(SentryCamera))] // What turns it
    [DefaultExecutionOrder(-50)] // Before the camera turns
    public class CameraSweep : MonoBehaviour // Eases the camera sweep
    {
        [SerializeField] float m_easeAngle = 28f; // Degrees before each side where it slows down
        [SerializeField, Range(0.05f, 1f)] float m_slowest = 0.15f; // Part of its speed at the side
        [SerializeField] float m_wait = 0.5f; // Seconds looking at each side

        const float k_sweep = 90f; // Degrees to each side (Senses kit)
        static readonly FieldInfo s_speed = typeof(SentryCamera).GetField("rotationSpeed", BindingFlags.Instance | BindingFlags.NonPublic); // Private in the kit

        SentryCamera m_sentry; // The camera
        float m_normalSpeed; // Degrees per second
        float m_front; // Where it looked at the start
        float m_lastYaw; // Last frame
        float m_waitUntil; // Waiting until this time
        int m_side; // Turning to this side

        // Remembers the normal speed and the front.
        void Start()
        {
            m_sentry = GetComponent<SentryCamera>(); // Required component
            if (s_speed == null) { enabled = false; return; } // The kit changed
            m_normalSpeed = (float)s_speed.GetValue(m_sentry); // Its speed
            m_front = m_lastYaw = transform.eulerAngles.y; // Its front
        }

        void OnDisable() { if (m_sentry && s_speed != null && m_normalSpeed > 0f) s_speed.SetValue(m_sentry, m_normalSpeed); } // As it was

        // Chooses the speed for this frame.
        void Update()
        {
            float yaw = transform.eulerAngles.y; // Where it looks
            float turned = Mathf.DeltaAngle(m_lastYaw, yaw); m_lastYaw = yaw; // Since the last frame
            if (m_sentry.PlayerWasDetected) { m_waitUntil = 0f; m_side = 0; s_speed.SetValue(m_sentry, m_normalSpeed); return; } // Following Ollie

            if (Mathf.Abs(turned) > 0.001f) // It moved
            {
                int side = turned > 0f ? 1 : -1; // To this side
                if (m_side != 0 && side != m_side) m_waitUntil = Time.time + m_wait; // It just changed side: wait
                m_side = side; // Remember
            }
            float left = k_sweep - Mathf.Abs(Mathf.DeltaAngle(m_front, yaw)); // Degrees to the nearest side
            float ease = Mathf.Lerp(m_slowest, 1f, Mathf.SmoothStep(0f, 1f, left / m_easeAngle)); // Slower near it
            s_speed.SetValue(m_sentry, Time.time < m_waitUntil ? 0f : m_normalSpeed * ease); // Turn
        }
    }
}
