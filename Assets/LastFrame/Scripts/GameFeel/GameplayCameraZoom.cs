using Unity.Cinemachine; // CinemachineCamera, CinemachineFollow
using UnityEngine; // MonoBehaviour
using UnityEngine.InputSystem; // Mouse wheel

namespace LastFrame.GameFeel // Game feel (Feel) of Last Frame
{
    /// <summary>
    /// Mouse wheel zoom of the gameplay Cinemachine camera (05/12). Replaces the zoom of TestRoomCamera, which stays in the
    /// scene disabled. It scales the follow offset (same angle, closer or farther) and eases it, so Feel's zoom punches
    /// (MMCinemachineZoom, field of view) and shakes keep working on top.
    /// </summary>
    [RequireComponent(typeof(CinemachineCamera))]
    public class GameplayCameraZoom : MonoBehaviour // Wheel zoom
    {
        [SerializeField] float m_minScale = 0.6f; // Closest (fraction of the base distance)
        [SerializeField] float m_maxScale = 1.35f; // Farthest
        [SerializeField] float m_step = 0.08f; // Per wheel notch
        [SerializeField] float m_smooth = 10f; // Easing speed

        CinemachineFollow m_follow; // Body of the camera
        Vector3 m_baseOffset; // Offset at scale 1
        float m_target = 1f, m_current = 1f; // Zoom scale

        void Awake()
        {
            m_follow = GetComponent<CinemachineFollow>(); // Follow body
            if (m_follow) m_baseOffset = m_follow.FollowOffset; // Designer's framing
        }

        void Update()
        {
            if (!m_follow || Time.timeScale <= 0f) return; // No body, or paused / cinematic
            var mouse = Mouse.current; // Wheel
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y; // Notches (120 per notch on Windows, 1 on WebGL)
                if (Mathf.Abs(wheel) > 0.01f) m_target = Mathf.Clamp(m_target - Mathf.Sign(wheel) * m_step, m_minScale, m_maxScale); // In or out
            }
            m_current = Mathf.Lerp(m_current, m_target, 1f - Mathf.Exp(-m_smooth * Time.unscaledDeltaTime)); // Ease
            m_follow.FollowOffset = m_baseOffset * m_current; // Same angle, new distance
        }
    }
}
