using System; // Action
using UnityEngine; // MonoBehaviour

namespace LastFrame.Level // Level pieces of Last Frame
{
    /// <summary>
    /// 10/12: a floor button of the boss gate (set 5). The cap sticks up and blinks red; when Ollie steps on it, it sinks
    /// and turns green for good. BossGate listens to OnPressed and opens when every button is down.
    /// No colliders: nobody trips on it and the NavMesh stays the same. Prefab: Resources/Level/PF_BotonPiso.
    /// </summary>
    public class FloorButton : MonoBehaviour // Pressure plate
    {
        [SerializeField] Renderer m_cap; // The part that lights up and sinks
        [SerializeField] Material m_offMaterial; // Red, not pressed
        [SerializeField] Material m_onMaterial; // Green, pressed
        [SerializeField] float m_radius = 0.8f; // How close her feet must be
        [SerializeField] float m_pressDepth = 0.1f; // How far the cap sinks
        [SerializeField] float m_blinkSpeed = 5f; // Red blink

        /// <summary>True once Ollie stepped on it.</summary>
        public bool IsPressed { get; private set; } // Stays down
        /// <summary>Ollie stepped on it (once).</summary>
        public event Action<FloorButton> OnPressed; // BossGate counts

        static readonly int k_baseColor = Shader.PropertyToID("_BaseColor"); // URP Unlit color
        Transform m_player; MaterialPropertyBlock m_block; Color m_offColor; // State

        // Finds Ollie and remembers the red to blink.
        void Start()
        {
            var health = FindAnyObjectByType<LastFrame.Player.PlayerHealth>(); if (health) m_player = health.transform; // Ollie
            m_block = new MaterialPropertyBlock(); // Reused
            m_offColor = m_offMaterial ? m_offMaterial.GetColor(k_baseColor) : Color.red; // Bright red
        }

        // Blinks while up and checks if Ollie is on it.
        void Update()
        {
            if (IsPressed || !m_cap) return; // Done
            float k = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(Time.time * m_blinkSpeed)); // 0.45..1
            m_block.SetColor(k_baseColor, m_offColor * k); m_cap.SetPropertyBlock(m_block); // Blink
            if (!m_player) return; // Nobody to step on it
            Vector3 d = m_player.position - transform.position; d.y = 0f; // Flat distance
            if (d.sqrMagnitude <= m_radius * m_radius) Press(); // Clack
        }

        /// <summary>Pushes the button down (Ollie, or the editor shortcut).</summary>
        public void Press()
        {
            if (IsPressed) return; // Once
            IsPressed = true; // Down
            if (m_cap)
            {
                m_cap.SetPropertyBlock(null); // Stop the blink
                if (m_onMaterial) m_cap.sharedMaterial = m_onMaterial; // Green
                m_cap.transform.localPosition -= Vector3.up * m_pressDepth; // Sinks
            }
            OnPressed?.Invoke(this); // Tell the gate
        }
    }
}
