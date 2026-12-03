using LastFrame.Enemies; // EnemyAI (hearing threshold)
using LastFrame.Player; // FootstepNoiseWaves (shared wave drawer)
using Senses2026; // Noise, TargetSenses, FactionNames
using UnityEngine; // MonoBehaviour, Rigidbody, Collision

namespace LastFrame.Props // Set props Ollie can push or throw
{
    /// <summary>
    /// A set prop that makes noise when it hits something hard enough (thrown, kicked, pushed into a wall).
    /// The louder the hit, the farther it is heard (set in meters on a plain floor; Senses still makes wood louder and carpet quieter).
    /// The noise goes through Senses like Ollie's steps, from the prop's own position, so guards walk to where it landed:
    /// a distraction. The same wave as Ollie's footsteps shows how far it was heard.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))] // Moves with physics
    [RequireComponent(typeof(Noise))] // Releases the noise
    [RequireComponent(typeof(TargetSenses))] // Noise origin for Senses (faction None = "something", not Ollie)
    public class NoisyProp : MonoBehaviour // Prop that clatters
    {
        [Tooltip("Hits slower than this (m/s) make no noise (sliding, small taps).")]
        [SerializeField] float m_minImpactSpeed = 1.5f; // Quiet below this
        [Tooltip("Hit speed (m/s) that makes the loudest noise.")]
        [SerializeField] float m_loudImpactSpeed = 8f; // Thrown hard
        [Tooltip("Meters at which a guard hears the softest hit that makes noise (plain floor).")]
        [SerializeField] float m_quietHeardAt = 3f; // A tap
        [Tooltip("Meters at which a guard hears the loudest hit (plain floor).")]
        [SerializeField] float m_loudHeardAt = 10f; // A crash
        [Tooltip("Seconds between two noises (a bouncing can makes one noise per bounce, not one per frame).")]
        [SerializeField] float m_cooldown = 0.2f; // Bounce spacing
        [Tooltip("Received dB a guard needs to hear it. Replaced by the enemies' own threshold when there are enemies.")]
        [SerializeField] float m_hearThresholdDb = 41f; // Same as EnemyAI m_hearAwareness

        Noise m_noise; // Senses noise of this prop
        float m_nextNoise; // When it can make noise again

        public event System.Action<float> OnNoise; // Heard distance in meters (sound, debug)

        // Sets the prop up as a Senses noise source: faction None, sound goes around walls, floors count.
        void Awake()
        {
            m_noise = GetComponent<Noise>(); // Required component
            m_noise.SetUseNavMesh(true); // Around walls, like Ollie's steps
            m_noise.SetSoundSurfacePropagation(true); // Landing on wood is louder
            m_noise.SetGroundCheckRange(0.35f); // Floor right under it
            GetComponent<TargetSenses>().Set_FactionName(FactionNames.None); // Guards react to "None" noises (distractions)
        }

        // Uses the enemies' threshold and listens to its own noise to draw the wave.
        void Start()
        {
            var enemy = FindAnyObjectByType<EnemyAI>(); // All enemies share it for now
            if (enemy) m_hearThresholdDb = enemy.HearThreshold; // Same rule the AI uses
            m_noise.OnAnyNoiseReleased += ShowWave; // Same wave as Ollie's footsteps
        }

        void OnDestroy() { if (m_noise) m_noise.OnAnyNoiseReleased -= ShowWave; } // Stop listening

        [Tooltip("Seconds after the set starts after which the prop makes noise even if it never came to rest (normally it arms as soon as it settles).")]
        [SerializeField] float m_maxSettleTime = 6f; // Safety net
        bool m_armed; // Settled once: hits count from now on
        bool Armed => m_armed || (m_armed = Time.timeSinceLevelLoad > m_maxSettleTime); // Armed by time if it never sleeps

        // Arms the prop the first time physics puts it to rest (the stack has settled).
        void FixedUpdate()
        {
            if (m_armed) return;
            var body = GetComponent<Rigidbody>(); // Required component
            if (body.IsSleeping() || body.linearVelocity.sqrMagnitude < 0.0025f && body.angularVelocity.sqrMagnitude < 0.01f && Time.timeSinceLevelLoad > 0.5f) m_armed = true; // At rest
        }

        void ShowWave(float db, Vector3 position) => FootstepNoiseWaves.Instance?.ShowNoise(db, position); // Draw it

        // A hit: louder the faster it was. Ollie's own capsule (pushing) does not count.
        void OnCollisionEnter(Collision collision)
        {
            if (collision.collider is CharacterController) return; // Touching Ollie is not a crash
            if (!Armed) return; // Still settling at the start of the set (stacks used to clatter for ~5 s and alert guards, 02/12/2026)
            float speed = collision.relativeVelocity.magnitude; // How hard
            if (speed < m_minImpactSpeed || Time.time < m_nextNoise) return; // Too soft, or just made noise
            m_nextNoise = Time.time + m_cooldown; // Bounce spacing
            float meters = Mathf.Lerp(m_quietHeardAt, m_loudHeardAt, Mathf.InverseLerp(m_minImpactSpeed, m_loudImpactSpeed, speed)); // Heard distance
            m_noise.ReleaseNoise(m_hearThresholdDb + 20f * Mathf.Log10(meters)); // dB that reach the threshold at that distance
            OnNoise?.Invoke(meters); // Listeners
        }
    }
}
