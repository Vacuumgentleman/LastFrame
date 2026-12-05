using LastFrame.Level; // SetDoor
using MoreMountains.Feedbacks; // MMF_Player
using UnityEngine; // MonoBehaviour

namespace LastFrame.GameFeel // Game feel (Feel) of Last Frame
{
    /// <summary>
    /// 3D exit door of the sets (05/12, built with ProBuilder by Tools > Last Frame > Game Feel): frame, a leaf on a hinge,
    /// a push bar and a lit SALIDA sign. Locked = red sign, leaf closed. When the tape opens the SetDoor the leaf swings open
    /// in real time (also during the cinematic pause) and the sign turns green; a Feel player adds a little bounce.
    /// The old sprite placeholder of the door stays in the prefab, only hidden.
    /// </summary>
    public class DoorVisual3D : MonoBehaviour // Look of the exit door
    {
        [SerializeField] SetDoor m_door; // Logic (tape check, E)
        [SerializeField] Transform m_hinge; // Pivot of the leaf
        [SerializeField] float m_openAngle = -105f; // Degrees around Y when open
        [SerializeField] float m_openSpeed = 2.2f; // How fast it swings (1/seconds)
        [SerializeField] Renderer m_sign; // SALIDA sign
        [SerializeField] Light m_signLight; // Glow of the sign
        [SerializeField] Color m_lockedColor = new Color(1f, 0.18f, 0.15f); // Red
        [SerializeField] Color m_openColor = new Color(0.25f, 1f, 0.45f); // Green
        [SerializeField] MMF_Player m_openFeedback; // Optional extra juice when it opens

        float m_t; // 0 closed .. 1 open
        bool m_wasOpen; // Previous frame state
        MaterialPropertyBlock m_block; // Sign color without new materials

        void Awake()
        {
            if (!m_door) m_door = GetComponentInParent<SetDoor>(); // Same object or parent
            m_block = new MaterialPropertyBlock();
            m_wasOpen = m_door && m_door.IsOpen; // Already open (editor test)
            m_t = m_wasOpen ? 1f : 0f;
            Apply();
        }

        void Update()
        {
            bool open = m_door && m_door.IsOpen; // Tape picked up?
            if (open && !m_wasOpen && m_openFeedback) m_openFeedback.PlayFeedbacks(transform.position, 1f); // Just opened
            m_wasOpen = open;
            m_t = Mathf.MoveTowards(m_t, open ? 1f : 0f, Time.unscaledDeltaTime * m_openSpeed); // Real time: works in the cinematic pause
            Apply();
        }

        void Apply()
        {
            float eased = 1f - Mathf.Pow(1f - m_t, 3f); // Ease out
            float overshoot = Mathf.Sin(m_t * Mathf.PI) * 0.08f; // Small swing past the end
            if (m_hinge) m_hinge.localRotation = Quaternion.Euler(0f, m_openAngle * (eased + overshoot * (m_t < 1f ? 1f : 0f)), 0f); // Swing
            Color c = Color.Lerp(m_lockedColor, m_openColor, m_t); // Sign color
            if (m_sign)
            {
                if (m_block == null) m_block = new MaterialPropertyBlock(); // Safe after a script reload in play mode
                m_sign.GetPropertyBlock(m_block);
                m_block.SetColor("_BaseColor", c); // URP Lit / Unlit
                m_block.SetColor("_EmissionColor", c * 2.5f); // Glow
                m_block.SetColor("_Color", c); // Other shaders
                m_sign.SetPropertyBlock(m_block);
            }
            if (m_signLight) m_signLight.color = c; // Light spill
        }
    }
}
