using LastFrame.Core; // DebugRanges, DebugShapes
using LastFrame.Player; // PlayerMovement (to find Ollie)
using Senses2026; // Noise, SensesSettings (floor sound factor)
using UnityEngine; // MonoBehaviour, LineRenderer, Color

namespace LastFrame.Enemies // Enemy scripts of Last Frame
{
    /// <summary>
    /// Debug circle around the enemy: if Ollie runs inside it, on the floor she is standing on now, this enemy hears her.
    /// Radius comes from EnemyAI's hearing threshold (Senses received dB) and the Senses floor factor under Ollie
    /// (wood louder, carpet quieter), so it grows or shrinks when she steps on another floor.
    /// It is the open-space distance: through walls the sound goes around along the NavMesh and is heard less far.
    /// </summary>
    [RequireComponent(typeof(EnemyAI))] // Source of the hearing threshold
    public class HearingRangeDisplay : MonoBehaviour // Enemy hearing debug view
    {
        [SerializeField] Color m_color = new Color(0.6f, 0.8f, 1f, 0.6f); // Light blue
        [SerializeField] float m_lineWidth = 0.04f; // Circle thickness
        [Tooltip("Noise used as reference for the circle. 60 dB = Ollie running (demo run clips).")]
        [SerializeField] float m_referenceNoiseDb = 60f; // Running footsteps

        EnemyAI m_ai; // Hearing threshold and state
        LineRenderer m_line; // Circle line

        static Noise s_ollieNoise; // Ollie's Senses noise emitter (shared by every circle)
        static int s_factorFrame = -1; // Frame of the cached floor factor
        static float s_floorFactor = 1f; // Senses dB factor of the floor under Ollie
        static readonly Collider[] s_hits = new Collider[16]; // Ground overlap buffer

        // Caches the AI and creates the circle line.
        void Start()
        {
            m_ai = GetComponent<EnemyAI>(); // Required component
            m_line = DebugRanges.CreateLine(transform, "HearingRange", m_lineWidth); // Circle child
            m_line.startColor = m_line.endColor = m_color; // Circle color
        }

        // Redraws the hearing circle around the enemy.
        void LateUpdate()
        {
            bool show = DebugRanges.Visible && m_ai.State != EnemyState.Dead; // Debug on and alive
            m_line.enabled = show; // Toggle line
            if (!show) return; // Nothing to draw
            float radius = m_ai.HearingRadiusFor(m_referenceNoiseDb * FloorFactor()); // How far a run on Ollie's floor is heard (~8.9 m on a plain floor)
            DebugShapes.Circle(m_line, transform.position + Vector3.up * 0.03f, radius); // Draw on the floor
        }

        // Same floor check as Senses Noise.ReleaseNoise: highest tagged collider under Ollie's feet. Once per frame for all circles.
        static float FloorFactor()
        {
            if (s_factorFrame == Time.frameCount) return s_floorFactor; // Already computed this frame
            s_factorFrame = Time.frameCount; // Mark
            s_floorFactor = 1f; // Plain floor
            if (!s_ollieNoise) { var ollie = FindAnyObjectByType<PlayerMovement>(); if (ollie) s_ollieNoise = ollie.GetComponent<Noise>(); } // Find once
            if (!s_ollieNoise || !s_ollieNoise.UseSoundSurfacePropagation) return s_floorFactor; // No floor factor in use
            int count = Physics.OverlapSphereNonAlloc(s_ollieNoise.transform.position, s_ollieNoise.GroundCheckRange, s_hits, ~s_ollieNoise.IgnoreLayers); // What is under her
            float highestY = float.MinValue; // Topmost tagged floor wins
            for (int i = 0; i < count; i++) // Every collider
            {
                if (!SensesSettings.Instance.ProvidePropagationFactor(s_hits[i], out float factor)) continue; // Untagged
                float y = s_hits[i].transform.position.y; // Same rule as Senses
                if (y > highestY) { highestY = y; s_floorFactor = factor; } // Keep the topmost
            }
            return s_floorFactor; // Factor for this frame
        }
    }
}
