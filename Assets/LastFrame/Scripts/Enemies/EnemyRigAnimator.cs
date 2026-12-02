using UnityEngine; // MonoBehaviour, Animator, SpriteRenderer
using UnityEngine.AI; // NavMeshAgent (real velocity)

namespace LastFrame.Enemies // Enemy scripts of Last Frame
{
    /// <summary>
    /// Drives a cut-out character rig (Blackthornprod 100 Fantasy Characters clips, in our own AC_Enemigo_* controllers with three states "idle", "move", "attack" and no transitions)
    /// from the EnemyAI: walks while the agent moves (faster clip while chasing), swings when the eraser hits,
    /// faces left or right on screen from where it goes (the rig is side view only), and turns ink blue when erased.
    /// Put it on the rig root (the object with the Animator). Temporary enemy art until the team's own spritesheet arrives.
    /// </summary>
    [RequireComponent(typeof(Animator))] // Plays idle / move / attack
    public class EnemyRigAnimator : MonoBehaviour // Enemy cut-out animation driver
    {
        [Tooltip("True when the drawing looks to the right at scale x = +1.")]
        [SerializeField] bool m_drawnFacingRight = false; // Most pack characters look left
        [Tooltip("Speed (m/s) above which it counts as walking.")]
        [SerializeField] float m_moveThreshold = 0.2f; // Ignore tiny slides
        [Tooltip("Clip speed while chasing (patrol and investigate play at 1).")]
        [SerializeField] float m_chaseAnimSpeed = 1.5f; // Running feel
        [Tooltip("Tint while chasing (white = no tint), so the danger reads at a glance.")]
        [SerializeField] Color m_chaseTint = new Color(1f, 0.78f, 0.78f); // Slight red
        [Tooltip("Tint when erased by ink or the corrector.")]
        [SerializeField] Color m_deadTint = new Color(0.15f, 0.15f, 0.45f); // Ink blue

        [Tooltip("Seconds the attack swing blocks idle / move (the pack attack clips last about 0.3-0.5 s).")]
        [SerializeField] float m_attackTime = 0.45f; // Eraser swing

        Animator m_animator; // Rig animations
        EnemyAI m_ai; // State and attack event
        NavMeshAgent m_agent; // Direction of travel
        SpriteRenderer[] m_parts; // Body, legs, arms... (tinted together)
        Color[] m_baseColors; // Original part colours
        Vector3 m_baseScale; // Rig scale (x sign flips it)
        Vector3 m_basePosition; // Rig offset that centres the drawing on the enemy (mirrored with it)
        bool m_left; // Facing left on screen
        EnemyState m_tintState = (EnemyState)(-1); // Last tint applied
        string m_current; // State playing now
        float m_attackEnd; // When the swing ends

        // Caches the enemy root and the rig parts.
        void Awake()
        {
            m_animator = GetComponent<Animator>(); // Required component
            m_ai = GetComponentInParent<EnemyAI>(); // Enemy root
            m_agent = GetComponentInParent<NavMeshAgent>();
            m_parts = GetComponentsInChildren<SpriteRenderer>(true); // Every drawn piece
            m_baseColors = new Color[m_parts.Length];
            for (int i = 0; i < m_parts.Length; i++) m_baseColors[i] = m_parts[i].color; // Remember them
            m_baseScale = transform.localScale; m_baseScale.x = Mathf.Abs(m_baseScale.x); // Positive base
            m_basePosition = transform.localPosition; // Centred as built
            m_left = !m_drawnFacingRight; // Start as drawn
        }

        void OnEnable() { if (m_ai) m_ai.OnAttack += HandleAttack; } // Swing on each hit
        void OnDisable() { if (m_ai) m_ai.OnAttack -= HandleAttack; }

        void HandleAttack(GameObject target) { m_attackEnd = Time.time + m_attackTime; Play("attack", true); FaceTowards(target.transform.position - transform.position); } // Eraser swing toward her

        // Walk / idle, clip speed, facing and tint from the AI every frame.
        void Update()
        {
            EnemyState state = m_ai ? m_ai.State : EnemyState.Patrol; // Current brain state
            if (state != m_tintState) ApplyTint(state); // Colour per state
            if (state == EnemyState.Dead) return; // Frozen while it flattens

            Vector3 velocity = m_agent ? m_agent.velocity : Vector3.zero; velocity.y = 0f; // Where it really goes
            bool moving = velocity.magnitude > m_moveThreshold;
            m_animator.speed = state == EnemyState.Chase ? m_chaseAnimSpeed : 1f; // Faster when hunting
            if (Time.time >= m_attackEnd) Play(moving ? "move" : "idle"); // Swing finished: idle <-> move
            if (Time.time >= m_attackEnd) FaceTowards(moving ? velocity : (m_ai ? m_ai.transform.forward : Vector3.zero)); // Look where it goes, or where it watches
            float sign = m_left == m_drawnFacingRight ? -1f : 1f; // Mirror when it looks the other way
            Vector3 scale = m_baseScale; scale.x *= sign; transform.localScale = scale; // Flip around the rig root
            Vector3 position = m_basePosition; position.x *= sign; transform.localPosition = position; // Keep the drawing centred on the enemy
        }

        // Left or right on screen from a world direction (straight up/down the screen keeps the last side).
        void FaceTowards(Vector3 direction)
        {
            var cam = Camera.main; if (!cam) return; // No camera: keep the last side
            Vector3 right = cam.transform.right; right.y = 0f; // Screen right on the floor
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f || right.sqrMagnitude < 0.0001f) return;
            float side = Vector3.Dot(direction.normalized, right.normalized); // + right, - left
            if (Mathf.Abs(side) > 0.15f) m_left = side < 0f; // Clear left/right only
        }

        // Plays a state by name (only when it changes, unless forced).
        void Play(string state, bool restart = false)
        {
            if (state == m_current && !restart) return; // Already playing
            m_current = state;
            m_animator.Play(state, 0, 0f); // From the start
        }

        // Tints every part: normal on patrol and investigate, slightly red chasing, ink blue erased.
        void ApplyTint(EnemyState state)
        {
            m_tintState = state;
            Color tint = state == EnemyState.Chase ? m_chaseTint : state == EnemyState.Dead ? m_deadTint : Color.white; // Per state
            for (int i = 0; i < m_parts.Length; i++) if (m_parts[i]) m_parts[i].color = m_baseColors[i] * tint; // Keep each part's own colour
            if (state == EnemyState.Dead) m_animator.speed = 0f; // Freeze the pose while it flattens
        }
    }
}
