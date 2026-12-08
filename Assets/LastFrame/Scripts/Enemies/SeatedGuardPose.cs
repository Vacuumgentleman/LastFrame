using UnityEngine; // MonoBehaviour
using UnityEngine.AI; // NavMeshAgent

namespace LastFrame.Enemies // Enemy scripts of Last Frame
{
    /// <summary>
    /// 05/12, fifth pass: the guard "watching cartoons" stood in front of the armchair instead of sitting in it.
    /// While it is calm and still at its post the drawing slides onto the seat, rises a little and squashes (sitting);
    /// when it gets up to investigate or chase it goes back to normal. Only the drawing moves: the brain, the NavMesh
    /// agent and the vision cone stay on the floor in front of the chair (the seat is a NavMesh island it cannot walk to).
    /// </summary>
    [RequireComponent(typeof(EnemyAI))]
    public class SeatedGuardPose : MonoBehaviour // Sits on a chair at its post
    {
        [Tooltip("Seat of the chair (its center is where the drawing sits). Empty = sit where it stands.")]
        [SerializeField] Transform m_seat; // Chair seat
        [Tooltip("Drawing that moves (empty = child Visual2D).")]
        [SerializeField] Transform m_visual; // Billboard sprite root
        [SerializeField] float m_seatHeight = 0.3f; // Meters the drawing rises when seated
        [SerializeField, Range(0.6f, 1f)] float m_seatedScaleY = 0.88f; // Slight squash: reads as sitting
        [SerializeField] float m_blendSpeed = 6f; // How fast it sits down / stands up
        [SerializeField] float m_postRadius = 0.6f; // Meters from the post that count as "at the post"
        [SerializeField] float m_finishRadius = 3f; // Closer than this and stopped: it walks the rest to the post by itself

        EnemyAI m_ai; // Brain
        NavMeshAgent m_agent; // Movement
        LastFrame.Core.SpriteWallGuard m_wallGuard; // Off while seated: the drawing on the chair read as touching a wall and pushed the guard away
        Vector3 m_post; // Start position
        Vector3 m_visualBase; // Normal local position of the drawing
        Vector3 m_visualScale; // Normal local scale of the drawing
        float m_seated; // 0 standing .. 1 seated
        CapsuleCollider m_seatBody; // Where the drawing sits: the guard's own capsule stays in front of the chair (08/12)

        void Awake()
        {
            m_ai = GetComponent<EnemyAI>();
            m_agent = GetComponent<NavMeshAgent>();
            m_wallGuard = GetComponent<LastFrame.Core.SpriteWallGuard>();
            if (!m_visual) m_visual = transform.Find("Visual2D");
            m_post = transform.position;
            if (m_visual) { m_visualBase = m_visual.localPosition; m_visualScale = m_visual.localScale; }
            m_seated = 1f; // Starts sitting
            if (m_seat) // Body that can be hit on the chair
            {
                var body = new GameObject("Cuerpo sentado"); // Child: its hits reach the guard
                body.layer = gameObject.layer; // Same layer
                body.transform.SetParent(transform, false); // Moves with it
                m_seatBody = body.AddComponent<CapsuleCollider>(); // Inside the chair, so it blocks nobody
                m_seatBody.radius = 0.45f; m_seatBody.height = 1.4f; m_seatBody.center = new Vector3(0f, 0.7f, 0f); // Size of the drawing
            }
        }

        void LateUpdate()
        {
            if (!m_visual) return;
            Vector3 flat = transform.position - m_post; flat.y = 0f;
            // Coming back: the wall guard stopped it ~2 m short (the chair is next to the post) and the brain took the post
            // as reached. The last meters are walked here, on the NavMesh, without the wall guard.
            bool finishing = m_ai.State == EnemyState.Patrol && flat.magnitude > 0.15f && flat.magnitude < m_finishRadius && m_agent && m_agent.isOnNavMesh && !m_agent.hasPath && !m_agent.pathPending;
            if (finishing) m_agent.Move(-flat.normalized * Mathf.Min(flat.magnitude, m_agent.speed * Time.deltaTime));
            bool calm = m_ai.State == EnemyState.Patrol && flat.magnitude <= m_postRadius && (!m_agent || m_agent.velocity.sqrMagnitude < 0.05f);
            float before = m_seated;
            m_seated = Mathf.MoveTowards(m_seated, calm ? 1f : 0f, Time.deltaTime * m_blendSpeed);
            if (m_wallGuard) m_wallGuard.enabled = m_seated <= 0f && !finishing; // Only while standing and walking on its own
            if (m_seatBody) m_seatBody.enabled = m_seated > 0.5f && m_ai.State != EnemyState.Dead; // Only while it sits
            if (before <= 0f && m_seated <= 0f) return; // Standing: leave the drawing to the Feel squash and the rig
            float k = Mathf.SmoothStep(0f, 1f, m_seated);
            Vector3 toSeat = Vector3.zero;
            if (m_seat) { Vector3 seat = m_seat.TryGetComponent<Renderer>(out var r) ? r.bounds.center : m_seat.position; toSeat = seat - transform.position; toSeat.y = 0f; }
            if (m_seatBody) m_seatBody.transform.localPosition = transform.InverseTransformVector(toSeat); // On the chair
            m_visual.localPosition = m_visualBase + transform.InverseTransformVector(toSeat * k + Vector3.up * (m_seatHeight * k));
            m_visual.localScale = new Vector3(m_visualScale.x, m_visualScale.y * Mathf.Lerp(1f, m_seatedScaleY, k), m_visualScale.z);
        }

        void OnDisable()
        {
            if (m_visual) { m_visual.localPosition = m_visualBase; m_visual.localScale = m_visualScale; } // Leave the drawing as it was
            if (m_seatBody) m_seatBody.enabled = false; // Not sitting any more
            if (m_wallGuard) m_wallGuard.enabled = true;
        }
    }
}
