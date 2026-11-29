using LastFrame.Enemies; // EnemyAI (hearing threshold)
using Senses2026; // Noise
using UnityEngine; // MonoBehaviour, Mathf

namespace LastFrame.Player // Player scripts of Last Frame
{
    /// <summary>
    /// How loud Ollie's footsteps are, set in meters ("an enemy hears this step up to X m on a plain floor").
    /// The Senses demo animation clips release fixed dB (walk 30, run 60, crouch 10); with those, walking was never
    /// heard at all. This turns each clip value into the dB that gives the chosen distance with the enemies' hearing
    /// threshold. Wood and carpet still change it afterwards (Senses floor factor).
    /// </summary>
    [RequireComponent(typeof(Noise))] // The noise it tunes
    public class FootstepNoiseLevels : MonoBehaviour // Footstep loudness by movement mode
    {
        [Tooltip("Meters at which an enemy hears a running step on a plain floor. 8.9 m = the old 60 dB.")]
        [SerializeField] float m_runHeardAt = 8.9f; // GDD: running heard at ~8 m
        [Tooltip("Meters at which an enemy hears a walking step on a plain floor. Less than running, but not silent.")]
        [SerializeField] float m_walkHeardAt = 3.5f; // Close guards notice
        [Tooltip("Meters at which an enemy hears a crouching step. 0 = silent.")]
        [SerializeField] float m_crouchHeardAt = 0f; // Crouching is the quiet way
        [Tooltip("Meters at which an enemy hears a crouching step on wood (floor tagged Wood). Creaky boards: crouching is not completely safe there.")]
        [SerializeField] float m_crouchOnWoodHeardAt = 1.8f; // Close guards notice
        static readonly Collider[] s_hits = new Collider[16]; // Ground check buffer
        [Tooltip("Received dB an enemy needs to hear a step. Replaced by the enemies' own threshold when there are enemies.")]
        [SerializeField] float m_hearThresholdDb = 41f; // Same as EnemyAI m_hearAwareness

        Noise m_noise; // Ollie's Senses noise

        public float RunHeardAt => m_runHeardAt; // For UI / debug
        public float WalkHeardAt => m_walkHeardAt; // For UI / debug

        // Hooks the remap into Senses Noise.
        void Awake()
        {
            m_noise = GetComponent<Noise>(); // Required component
        }

        // Uses the enemies' real threshold, so the meters stay true.
        void Start()
        {
            var enemy = FindAnyObjectByType<EnemyAI>(); // All enemies share it for now
            if (enemy) m_hearThresholdDb = enemy.HearThreshold; // Same rule the AI uses
        }

        void OnEnable() => GetComponent<Noise>().NoiseRemap = Remap; // Take over the clip values
        void OnDisable() { if (m_noise && m_noise.NoiseRemap == Remap) m_noise.NoiseRemap = null; } // Back to the clip values

        // Clip dB -> game dB: below 20 = crouching, below 45 = walking, the rest = running (other noises keep their value above 70).
        float Remap(float clipDb)
        {
            if (clipDb > 70f) return clipDb; // Test noises / other sources: untouched
            bool crouching = clipDb < 20f; // Movement mode from the clip value
            float meters = crouching ? m_crouchHeardAt : clipDb < 45f ? m_walkHeardAt : m_runHeardAt; // Plain-floor distance
            float factor = FloorFactor(out string floorTag); // Senses multiplies the dB by this right after
            if (crouching && floorTag == "Wood") { meters = m_crouchOnWoodHeardAt; factor = Mathf.Max(0.01f, factor); } // Creaky boards give her away even crouching
            else factor = 1f; // Other modes: let Senses apply the floor as usual
            if (meters <= 0.01f) return 0f; // Silent
            float db = m_hearThresholdDb + 20f * Mathf.Log10(meters); // dB that reach the threshold exactly at that distance
            return db / factor; // Crouch on wood: undo the Senses factor so the distance is exactly m_crouchOnWoodHeardAt
        }

        // Same floor rule as Senses Noise: the topmost tagged collider under her feet decides the factor.
        float FloorFactor(out string floorTag)
        {
            floorTag = null; float factor = 1f; // Plain floor
            if (!m_noise.UseSoundSurfacePropagation) return factor; // Floors ignored
            int count = Physics.OverlapSphereNonAlloc(transform.position, m_noise.GroundCheckRange, s_hits, ~m_noise.IgnoreLayers); // Under her
            float highestY = float.MinValue; // Topmost wins
            for (int i = 0; i < count; i++)
            {
                if (!SensesSettings.Instance.ProvidePropagationFactor(s_hits[i], out float f)) continue; // Untagged
                float y = s_hits[i].transform.position.y; // Same rule as Senses
                if (y > highestY) { highestY = y; factor = f; floorTag = s_hits[i].tag; } // Keep the topmost
            }
            return factor; // Factor of the floor she stands on
        }
    }
}
