using LastFrame.Enemies; // EnemyAI (hearing threshold)
using LastFrame.Player; // PlayerMovement (running / walking / crouching), FootstepNoiseWaves
using Senses2026; // Noise, TargetSenses, FactionNames
using UnityEngine; // MonoBehaviour, Bounds

namespace LastFrame.Props // Set props that make noise
{
    /// <summary>
    /// A patch of floor that crunches when Ollie walks on it (broken glass, film strips, bubble wrap).
    /// Each step inside the patch makes a Senses noise at her feet: loud running, less walking, a little even crouching,
    /// so the player either goes around it or crosses it slowly. Same wave and same hearing rule as her footsteps.
    /// </summary>
    public class CrunchyFloor : MonoBehaviour // Noisy floor patch
    {
        [Tooltip("Size of the patch on the floor (meters, X and Z).")]
        [SerializeField] Vector2 m_size = new Vector2(1.8f, 1.8f); // Patch size
        [Tooltip("Meters at which a guard hears one step on the patch: running, walking, crouching.")]
        [SerializeField] float m_runHeardAt = 11f; // Crash
        [SerializeField] float m_walkHeardAt = 6.5f; // Crunch
        [SerializeField] float m_crouchHeardAt = 3f; // Careful crunch
        [Tooltip("Seconds between two crunches: running, walking, crouching.")]
        [SerializeField] Vector3 m_stepInterval = new Vector3(0.35f, 0.6f, 0.9f); // Run, walk, crouch
        [Tooltip("Received dB a guard needs to hear it. Replaced by the enemies' own threshold when there are enemies.")]
        [SerializeField] float m_hearThresholdDb = 41f; // Same as EnemyAI m_hearAwareness

        Noise m_noise; // Noise source (child moved to her feet before each crunch)
        PlayerMovement m_ollie; // Ollie
        float m_nextStep; // When the next crunch can sound

        public Vector2 Size => m_size; // For the builder

        // Creates the noise source: a child with Senses Noise and TargetSenses (faction None, like any noise trap).
        void Awake()
        {
            var source = new GameObject("Origen del crujido").transform; // Moved to her feet on every step
            source.SetParent(transform, false);
            source.gameObject.AddComponent<TargetSenses>().Set_FactionName(FactionNames.None); // Guards react to None noises
            m_noise = source.gameObject.AddComponent<Noise>();
            m_noise.SetUseNavMesh(true); // Around walls, like her steps
            m_noise.SetSoundSurfacePropagation(false); // The patch itself is the floor sound
        }

        // Threshold and wave drawer.
        void Start()
        {
            var enemy = FindAnyObjectByType<EnemyAI>(); // All enemies share it for now
            if (enemy) m_hearThresholdDb = enemy.HearThreshold; // Same rule the AI uses
            m_ollie = FindAnyObjectByType<PlayerMovement>(); // Ollie
            m_noise.OnAnyNoiseReleased += ShowWave; // Same wave as her footsteps
        }

        void OnDestroy() { if (m_noise) m_noise.OnAnyNoiseReleased -= ShowWave; } // Stop listening

        void ShowWave(float db, Vector3 position) => FootstepNoiseWaves.Instance?.ShowNoise(db, position); // Draw it

        // A crunch every step while she moves on the patch.
        void Update()
        {
            if (!m_ollie || !m_ollie.IsMoving || !m_ollie.IsGrounded) return; // Still or in the air
            Vector3 local = transform.InverseTransformPoint(m_ollie.transform.position); // Her feet in patch space
            if (Mathf.Abs(local.x) > m_size.x * 0.5f || Mathf.Abs(local.z) > m_size.y * 0.5f || Mathf.Abs(local.y) > 1f) return; // Not on it
            if (Time.time < m_nextStep) return; // Between steps
            bool crouch = m_ollie.IsCrouching, run = m_ollie.IsRunning; // Movement mode
            m_nextStep = Time.time + (run ? m_stepInterval.x : crouch ? m_stepInterval.z : m_stepInterval.y); // Next crunch
            float meters = run ? m_runHeardAt : crouch ? m_crouchHeardAt : m_walkHeardAt; // How far it is heard
            m_noise.transform.position = m_ollie.transform.position; // Sound from her feet
            m_noise.ReleaseNoise(m_hearThresholdDb + 20f * Mathf.Log10(meters)); // dB that reach the threshold at that distance
        }

        // The patch outline in the Scene view.
        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.6f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.up * 0.02f, new Vector3(m_size.x, 0.04f, m_size.y));
        }
    }
}
