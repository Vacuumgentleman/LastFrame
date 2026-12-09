using System.Collections.Generic; // List
using LastFrame.Enemies; // EnemyAI
using LastFrame.Player; // PlayerMovement
using UnityEngine; // MonoBehaviour, Transform

namespace LastFrame.Level // Level pieces of Last Frame
{
    /// <summary>
    /// Tall plants Ollie hides in: the ones around her lean away and shake as she moves, so she looks surrounded by leaves
    /// and is still visible. The same for an enemy that walks in. How much they hide her from the guards is in the Senses Stealth Zone of this same object.
    /// 09/12: crouched inside the plants, the security cameras cannot see her at all (CameraAlarm, StealthIndicator).
    /// </summary>
    public class HidingBush : MonoBehaviour // Plants that make room for Ollie
    {
        [Tooltip("Plants of the patch.")]
        [SerializeField] Transform[] m_plants; // Filled in the prefab
        [Tooltip("Meters from Ollie or an enemy at which a plant starts to lean.")]
        [SerializeField] float m_reach = 1.1f; // Lean radius
        [Tooltip("Degrees a plant leans when someone is on it.")]
        [SerializeField] float m_lean = 42f; // Full lean
        [Tooltip("Degrees the leaves shake while someone moves between them.")]
        [SerializeField] float m_shake = 5f; // Rustle
        [Tooltip("How fast the plants lean and come back.")]
        [SerializeField] float m_speed = 8f; // Follow speed

        Quaternion[] m_rest; // Rotation of each plant at rest
        Quaternion[] m_bend; // Current lean of each plant
        readonly List<Transform> m_bodies = new List<Transform>(); // Ollie and the enemies
        readonly List<Vector4> m_inside = new List<Vector4>(); // The ones near now: position and shake
        readonly Dictionary<Transform, Vector3> m_last = new Dictionary<Transform, Vector3>(); // Where each one was last frame
        Bounds m_area; // Whole patch
        bool m_still = true; // Nothing to animate
        Collider m_zone; // Trigger of the Stealth Zone (where she hides)
        static readonly List<HidingBush> s_all = new List<HidingBush>(); // Plants awake now

        /// <summary>True when a point on the floor is inside the hiding area of some plants.</summary>
        public static bool Covers(Vector3 feet)
        {
            foreach (var bush in s_all) // Every patch
            {
                if (!bush.m_zone || !bush.m_zone.enabled) continue; // No hiding area
                Bounds area = bush.m_zone.bounds; // Trigger box
                if (feet.x >= area.min.x && feet.x <= area.max.x && feet.z >= area.min.z && feet.z <= area.max.z) return true; // Inside, seen from above
            }
            return false; // In the open
        }

        // Joins the list.
        void OnEnable() => s_all.Add(this); // Awake

        // Leaves the list.
        void OnDisable() => s_all.Remove(this); // Asleep

        // Remembers how each plant stands.
        void Awake()
        {
            m_rest = new Quaternion[m_plants.Length]; // One per plant
            m_bend = new Quaternion[m_plants.Length]; // One per plant
            m_area = new Bounds(transform.position, Vector3.zero); // Starts at the center
            for (int i = 0; i < m_plants.Length; i++) // Every plant
            {
                m_rest[i] = m_plants[i].rotation; // Standing
                m_bend[i] = Quaternion.identity; // No lean
                m_area.Encapsulate(m_plants[i].position); // Grow the area
            }
            m_area.Expand(new Vector3(m_reach * 2f, 10f, m_reach * 2f)); // Up to the lean radius
            m_zone = GetComponent<Collider>(); // Hiding area
        }

        // Finds everyone who can walk through the plants.
        void Start()
        {
            var ollie = FindAnyObjectByType<PlayerMovement>(); // Ollie
            if (ollie) m_bodies.Add(ollie.transform); // First
            foreach (var enemy in FindObjectsByType<EnemyAI>()) m_bodies.Add(enemy.transform); // And the enemies
        }

        // Leans the plants near someone and lets the others stand up again.
        void Update()
        {
            CollectInside(); // Who is here
            if (m_inside.Count == 0 && m_still) return; // Nothing to do
            m_still = m_inside.Count == 0; // Keep going until every plant stands
            float follow = 1f - Mathf.Exp(-m_speed * Time.deltaTime); // Same feel at any frame rate
            for (int i = 0; i < m_plants.Length; i++) // Every plant
            {
                m_bend[i] = Quaternion.Slerp(m_bend[i], TargetLean(i), follow); // Smooth
                if (Quaternion.Angle(m_bend[i], Quaternion.identity) > 0.2f) m_still = false; // Still moving
                m_plants[i].rotation = m_bend[i] * m_rest[i]; // Apply
            }
        }

        // Lists who is inside or next to the patch, and shakes the leaves of the ones that move.
        void CollectInside()
        {
            m_inside.Clear(); // Start over
            foreach (var body in m_bodies) // Ollie and the enemies
            {
                if (!body || !body.gameObject.activeInHierarchy || !m_area.Contains(body.position)) continue; // Erased or far
                Vector3 feet = body.position; // Where it stands
                bool moving = m_last.TryGetValue(body, out Vector3 last) && (feet - last).magnitude > 0.3f * Time.deltaTime; // Faster than 0.3 m/s
                m_last[body] = feet; // Remember
                m_inside.Add(new Vector4(feet.x, feet.y, feet.z, moving ? m_shake : 0f)); // Position and shake
            }
        }

        // Lean of a plant: away from the closest one.
        Quaternion TargetLean(int i)
        {
            float best = 0f; // Strongest push
            Quaternion lean = Quaternion.identity; // Standing
            foreach (var body in m_inside) // Everyone here
            {
                Vector3 away = m_plants[i].position - (Vector3)body; // From the feet to the plant
                away.y = 0f; // Flat
                float push = Mathf.SmoothStep(0f, 1f, 1f - away.magnitude / m_reach); // 1 on the plant, 0 at the edge
                if (push <= best) continue; // Someone else is closer
                best = push; // Strongest so far
                if (away.sqrMagnitude < 0.0001f) away = Vector3.forward; // Right on it: lean back
                float angle = push * (m_lean + body.w * Mathf.Sin(Time.time * 24f + i * 1.7f)); // Lean and shake
                lean = Quaternion.AngleAxis(angle, Vector3.Cross(Vector3.up, away.normalized)); // Away from it
            }
            return lean; // Target rotation
        }
    }
}
