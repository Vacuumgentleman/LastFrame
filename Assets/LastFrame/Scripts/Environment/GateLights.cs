using UnityEngine; // MonoBehaviour

namespace LastFrame.Level // Level pieces of Last Frame
{
    /// <summary>
    /// 10/12: bulbs over the boss gate (set 5), one per floor button (up to 6), lit left to right as they are pressed.
    /// All green when the gate opens, all red when it shuts behind Ollie. Prefab: Resources/Level/PF_LucesReja.
    /// </summary>
    public class GateLights : MonoBehaviour // Button counter
    {
        [Tooltip("Bulbs from left to right.")]
        [SerializeField] Renderer[] m_bulbs; // One per button
        [SerializeField] Material m_offMaterial; // Dark
        [SerializeField] Material m_onMaterial; // Green
        [SerializeField] Material m_sealedMaterial; // Red
        [SerializeField] Transform m_plate; // Board behind the bulbs
        [SerializeField] float m_spacing = 0.56f; // Between bulbs

        /// <summary>Shows one bulb per button, centered over the door; the rest are hidden.</summary>
        public void SetCount(int count)
        {
            count = Mathf.Clamp(count, 1, m_bulbs.Length); // What the prefab has
            for (int i = 0; i < m_bulbs.Length; i++)
            {
                if (!m_bulbs[i]) continue; // Missing
                m_bulbs[i].gameObject.SetActive(i < count); // Only the ones used
                var p = m_bulbs[i].transform.localPosition; p.x = (i - (count - 1) * 0.5f) * m_spacing; m_bulbs[i].transform.localPosition = p; // Centered
            }
            if (m_plate) { var s = m_plate.localScale; s.x = count * m_spacing + 0.3f; m_plate.localScale = s; } // Board fits the row
        }

        /// <summary>Lights the first bulbs (one per button pressed).</summary>
        public void Show(int lit)
        {
            for (int i = 0; i < m_bulbs.Length; i++) if (m_bulbs[i]) m_bulbs[i].sharedMaterial = i < lit ? m_onMaterial : m_offMaterial; // Left to right
        }

        /// <summary>The gate shut behind Ollie: every bulb goes red.</summary>
        public void Seal()
        {
            foreach (var bulb in m_bulbs) if (bulb) bulb.sharedMaterial = m_sealedMaterial; // Red
        }
    }
}
