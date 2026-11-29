using LastFrame.Core; // DebugRanges
using LastFrame.Player; // PlayerMovement (to find Ollie)
using Senses2026; // Senses, Stealth
using UnityEngine; // MonoBehaviour, LineRenderer, Color

namespace LastFrame.Enemies // Enemy scripts of Last Frame
{
    /// <summary>
    /// Debug cone on the floor with the enemy's real vision (angle and radius from Senses), tinted by its state.
    /// The cone is clipped the same way Senses checks the view: a line from the enemy's eyes (Senses position + offset)
    /// to the middle of Ollie's body, so low furniture near the enemy does not hide her but furniture next to her does.
    /// The inner arc is the instant zone: inside it the enemy spots Ollie at once (EnemyAI InstantSpotReach),
    /// and it shrinks with her stealth (crouching, darkness). Outside it, near the edge, spotting her takes much longer.
    /// </summary>
    [RequireComponent(typeof(Senses))] // Source of the vision values
    public class VisionConeDisplay : MonoBehaviour // Enemy vision debug view
    {
        [SerializeField] float m_lineWidth = 0.06f; // Cone outline thickness
        [SerializeField] Color m_calmColor = new Color(1f, 0.85f, 0.2f, 0.8f); // Patrol: yellow
        [SerializeField] Color m_suspiciousColor = new Color(1f, 0.6f, 0.1f, 0.9f); // Investigate: orange
        [SerializeField] Color m_alertColor = new Color(1f, 0.2f, 0.2f, 1f); // Chase: red
        [Tooltip("Height of Ollie's body middle used when she is not in the scene (meters above her feet).")]
        [SerializeField] float m_defaultTargetHeight = 0.75f; // Middle of a 1.5 m capsule
        [Tooltip("Distance between view checks along each ray (meters). Smaller = more exact edge, more raycasts.")]
        [SerializeField] float m_step = 0.25f; // Sampling step along each ray
        [Tooltip("Seconds between cone recalculations.")]
        [SerializeField] float m_refreshTime = 0.1f; // Raycasts are not needed every frame
        [SerializeField] int m_rays = 30; // Rays across the cone (more = smoother edge)
        [Tooltip("Draw the inner arc where the enemy spots Ollie fast (changes with her stealth).")]
        [SerializeField] bool m_showFastZone = true; // Inner arc on/off
        [Tooltip("Show it even with the F3 debug view off (security cameras: the player must see where they look).")]
        [SerializeField] bool m_alwaysVisible = false; // Cameras: gameplay info, not debug

        Senses m_senses; // Cached Senses
        EnemyAI m_ai; // Optional state source
        CameraAlarm m_alarm; // Optional: security camera (red while it sees Ollie)
        Transform m_self; // Whole enemy / camera object (its own colliders never block the view)
        LineRenderer m_line; // Cone line
        LineRenderer m_fastLine; // Inner arc line
        CharacterController m_ollie; // Ollie's capsule (body middle height)
        Stealth m_ollieStealth; // Ollie's stealth (shrinks the fast zone)
        float[] m_rayLength; // Last computed visible length of each ray
        float m_nextRefresh; // When to recalculate

        public float TargetHeight => m_ollie ? m_ollie.center.y * m_ollie.transform.lossyScale.y : m_defaultTargetHeight; // Middle of Ollie's body now

        // Caches components and creates the cone lines.
        void Start()
        {
            m_senses = GetComponent<Senses>(); // Required component
            m_ai = GetComponent<EnemyAI>(); // Optional
            m_alarm = GetComponent<CameraAlarm>(); // Optional
            m_self = transform; while (m_self.parent && m_self.parent.name != "Enemies") m_self = m_self.parent; if (!m_self.parent) m_self = transform; // Up to the object under Enemies
            m_line = DebugRanges.CreateLine(transform, "VisionCone", m_lineWidth); // Cone child
            m_fastLine = DebugRanges.CreateLine(transform, "VisionConeFast", m_lineWidth * 0.6f); // Inner arc child
            m_rayLength = new float[m_rays + 1]; // One length per ray
        }

        // Redraws the cone from the enemy's position and facing.
        void LateUpdate()
        {
            bool alive = !m_ai || m_ai.State != EnemyState.Dead; // Hide when erased
            bool show = (DebugRanges.Visible || m_alwaysVisible) && alive && m_senses.enabled && (!m_ai || m_ai.UseVision); // Debug on, sensing and not blind
            m_line.enabled = show; // Toggle line
            m_fastLine.enabled = show && m_showFastZone; // Toggle inner arc
            if (!show) return; // Nothing to draw

            if (!m_ollie) { var ollie = FindAnyObjectByType<PlayerMovement>(); if (ollie) { m_ollie = ollie.GetComponent<CharacterController>(); m_ollieStealth = ollie.GetComponent<Stealth>(); } } // Find Ollie once

            Color c = m_alarm ? (m_alarm.IsRinging ? m_alertColor : m_calmColor) : !m_ai ? m_calmColor : m_ai.State == EnemyState.Chase ? m_alertColor : m_ai.State == EnemyState.Investigate ? m_suspiciousColor : m_calmColor; // Color by state
            m_line.startColor = m_line.endColor = c; // Apply color
            m_fastLine.startColor = m_fastLine.endColor = new Color(c.r, c.g, c.b, c.a * 0.6f); // Same color, softer

            float radius = m_senses.Central_VisionRadius; // Senses central vision
            float angle = m_senses.Central_VisionAngle; // Full angle
            if (Time.time >= m_nextRefresh) { m_nextRefresh = Time.time + m_refreshTime; ClipRays(angle, radius); } // Recalculate the clipping
            Draw(angle, radius); // Lines from the cached lengths
        }

        // Floor height under the viewer: an enemy stands on it; a camera is up on a pole, so it looks for the floor below (once).
        float FloorY()
        {
            if (!m_alarm) return transform.position.y; // Enemies: their feet
            if (m_floorY == null)
            {
                m_floorY = m_self.position.y; // Fallback: base of the camera object
                foreach (var hit in Physics.RaycastAll(transform.position, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore))
                    if (!hit.transform.IsChildOf(m_self) && hit.point.y < transform.position.y && (m_floorY == m_self.position.y || hit.point.y > m_floorY)) m_floorY = hit.point.y; // Topmost floor below
            }
            return m_floorY.Value;
        }
        float? m_floorY; // Cached floor under a camera

        // Where Senses looks from: its transform (or Eyes) plus the position offset.
        Vector3 EyePosition()
        {
            Transform eyes = m_senses.Eyes ? m_senses.Eyes : transform; // Senses eye transform
            return eyes.position + (m_senses.Use_OffsetPosition ? m_senses.Offset_Position : Vector3.zero); // Same as Senses grab_frameVaraibles
        }

        // For each ray, finds how far Ollie can stand before something blocks the eye -> body line.
        void ClipRays(float fullAngle, float radius)
        {
            Vector3 eye = EyePosition(); // Line start
            Vector3 forward = transform.forward; // Enemy facing
            forward.y = 0f; // Flat
            forward.Normalize(); // Unit direction
            float targetHeight = TargetHeight; // Middle of Ollie's body
            int mask = ~m_senses.IgnoreLayers.value; // Same layers Senses uses (Legacy layer solution)
            for (int i = 0; i <= m_rays; i++) // Every ray from left to right
            {
                float a = Mathf.Lerp(-fullAngle * 0.5f, fullAngle * 0.5f, i / (float)m_rays); // Ray angle
                Vector3 dir = Quaternion.Euler(0f, a, 0f) * forward; // Ray direction
                float visible = radius; // Full length by default
                for (float d = m_step; d <= radius + 0.001f; d += m_step) // Walk outwards
                {
                    Vector3 body = new Vector3(transform.position.x, FloorY() + targetHeight, transform.position.z) + dir * d; // Ollie's body middle at this distance (on the floor, also for cameras up on a pole)
                    if (Blocked(eye, body, mask)) { visible = Mathf.Max(0f, d - m_step); break; } // First blocked point
                }
                m_rayLength[i] = visible; // Cache
            }
        }

        // True when something other than the enemy itself or Ollie is between the two points.
        bool Blocked(Vector3 from, Vector3 to, int mask)
        {
            Vector3 delta = to - from; // Line
            foreach (var hit in Physics.RaycastAll(from, delta.normalized, delta.magnitude, mask, QueryTriggerInteraction.UseGlobal)) // Same trigger rule as Senses
            {
                if (hit.transform == m_self || hit.transform.IsChildOf(m_self)) continue; // The enemy / camera itself (pole included)
                if (hit.collider is CharacterController) continue; // Ollie does not block the view
                return true; // Wall or prop
            }
            return false; // Clear line
        }

        // Draws the outer cone and the inner fast arc from the cached ray lengths.
        void Draw(float fullAngle, float radius)
        {
            Vector3 floor = new Vector3(transform.position.x, FloorY() + 0.03f, transform.position.z); // Cone tip on the floor (below a camera, not at its height)
            Vector3 forward = transform.forward; // Enemy facing
            forward.y = 0f; // Flat
            forward.Normalize(); // Unit direction
            m_line.loop = true; // Close back to the tip
            m_line.positionCount = m_rays + 2; // Tip + one point per ray
            m_line.SetPosition(0, floor); // Tip

            // Senses adds (R^2 - d^2) / R^2 x (1 - stealth) per check: half speed or more inside this radius.
            float stealth = m_ollieStealth ? m_ollieStealth.ProvideTotalStealthBuff() : 0f; // Ollie's stealth now
            float keep = 1f - stealth; // Share of awareness that still gets through
            float fastRadius = m_ai ? m_ai.InstantSpotReach : (keep > 0.5f ? radius * Mathf.Sqrt(1f - 0.5f / keep) : 0f); // Enemy AI: the instant-spot zone; else Senses half-speed zone
            m_fastLine.loop = false; // Open arc
            m_fastLine.positionCount = m_rays + 1; // One point per ray
            m_fastLine.enabled &= fastRadius > 0.05f; // Hide when too stealthy

            for (int i = 0; i <= m_rays; i++) // Every ray
            {
                float a = Mathf.Lerp(-fullAngle * 0.5f, fullAngle * 0.5f, i / (float)m_rays); // Ray angle
                Vector3 dir = Quaternion.Euler(0f, a, 0f) * forward; // Ray direction
                m_line.SetPosition(i + 1, floor + dir * m_rayLength[i]); // Point where the view ends
                m_fastLine.SetPosition(i, floor + dir * Mathf.Min(fastRadius, m_rayLength[i])); // Fast zone, also clipped
            }
        }
    }
}
