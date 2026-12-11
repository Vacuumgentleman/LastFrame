using System.Collections; // Coroutines
using LastFrame.Audio; // GameAudio, SoundIds
using LastFrame.Core; // IDamageable, DamageInfo, Billboard
using LastFrame.GameFeel; // FeelPopups, GameFeelDirector
using UnityEngine; // MonoBehaviour
using UnityEngine.AI; // NavMeshAgent

namespace LastFrame.Enemies // Enemy scripts of Last Frame
{
    /// <summary>
    /// A false copy of El Reemplazo (act 2 of the fight): looks, walks and attacks like it, but any hit bursts it into pixels.
    /// Built while playing from the boss's own drawing (Create). It does not count as a guard.
    /// </summary>
    public class BossCopy : MonoBehaviour, IDamageable // False boss
    {
        const float k_reach = 2.9f, k_angle = 140f, k_windup = 0.75f, k_recover = 1f; // Same swing as the boss
        static readonly Color k_warn = new Color(1f, 0.22f, 0.18f, 1f), k_tint = new Color(1f, 0.82f, 0.82f); // Floor warning and chase tint of the boss

        BossInkFight m_fight; // Who made it
        NavMeshAgent m_agent; // Movement
        Animator m_animator; // Drawing
        Transform m_rig; // Drawing root
        SpriteRenderer[] m_parts; // To flash red
        Vector3 m_rigScale, m_rigPosition; // Facing right
        string m_walk, m_attack; // Clips
        bool m_left, m_busy, m_gone; // State
        float m_nextPath; // Next path update
        BossMoveset.Telegraph m_warning; // Arc on the floor

        /// <summary>Makes a copy at a point.</summary>
        public static BossCopy Create(BossInkFight fight, BossReplacement boss, BossRigAnimator rig, Vector3 position)
        {
            var go = new GameObject("Copia de El Reemplazo"); // Root
            go.SetActive(false); // Set up first
            go.transform.position = position; go.transform.localScale = boss.transform.lossyScale; // Same size
            go.layer = boss.gameObject.layer; // Same layer
            var capsule = boss.GetComponent<CapsuleCollider>(); // Same body
            var body = go.AddComponent<CapsuleCollider>(); // To be hit
            if (capsule) { body.center = capsule.center; body.radius = capsule.radius; body.height = capsule.height; }
            var visual = new GameObject("Visual2D"); visual.transform.SetParent(go.transform, false); visual.AddComponent<Billboard>(); // Faces the camera
            rig.ResetToWalk(); // Restore upright bones via WriteDefaults before cloning (fixes hunched copies after Boss_call / Boss_stunned)
            var drawing = Instantiate(rig.gameObject, visual.transform); // Same drawing
            drawing.transform.localPosition = rig.transform.localPosition; drawing.transform.localScale = rig.transform.localScale; drawing.transform.localRotation = Quaternion.identity; // Same place
            var driver = drawing.GetComponent<BossRigAnimator>(); driver.enabled = false; // This script moves the drawing
            var copy = go.AddComponent<BossCopy>(); // Brain
            copy.m_fight = fight; copy.m_rig = drawing.transform; copy.m_animator = drawing.GetComponent<Animator>(); // Parts
            copy.m_animator.applyRootMotion = false; // Same as BossRigAnimator
            copy.m_walk = rig.WalkState; copy.m_attack = rig.AttackState; // Clips
            float sign = Mathf.Sign(drawing.transform.localScale.x); // Is it mirrored now?
            Vector3 s = drawing.transform.localScale; s.x = Mathf.Abs(s.x); copy.m_rigScale = s; // Facing right
            Vector3 p = drawing.transform.localPosition; p.x *= sign; copy.m_rigPosition = p; // Same
            go.SetActive(true); // Alive
            return copy;
        }

        // Finishes the set up once it is on the NavMesh.
        void Start()
        {
            m_parts = m_rig.GetComponentsInChildren<SpriteRenderer>(true); // Every part
            foreach (var part in m_parts) part.enabled = true; // Seen
            SetColor(k_tint); // Same tint as the boss
            m_agent = gameObject.AddComponent<NavMeshAgent>(); // Walks
            m_agent.radius = 0.4f; m_agent.height = 2f; m_agent.acceleration = 12f; m_agent.angularSpeed = 360f; m_agent.stoppingDistance = 0.3f; // Like the boss
            m_animator.updateMode = AnimatorUpdateMode.Normal; // Game time
            m_animator.Play(m_walk, 0, Random.value); // Not in step with the others
            m_animator.Update(0f); // Snap straight into the walk pose
        }

        // Cleans up its floor warning.
        void OnDestroy() { m_warning?.Destroy(); }

        // Walks around Ollie and swings when it is its turn.
        void Update()
        {
            if (m_gone || !m_agent || !m_agent.isOnNavMesh) return; // Not ready
            if (m_busy) return; // Swinging
            if (m_fight.Frozen) { m_agent.isStopped = true; m_agent.velocity = Vector3.zero; m_animator.speed = 0f; return; } // The fight waits
            Vector3 ollie = m_fight.Ollie.position; // Target
            if (m_fight.TakeTurn(transform.position)) { StartCoroutine(Swing()); return; } // Its turn to attack
            if (Time.time >= m_nextPath) // Keep coming
            {
                m_nextPath = Time.time + 0.2f; // A few times per second
                m_agent.isStopped = false; m_agent.speed = m_fight.CopySpeed; m_agent.SetDestination(m_fight.SlotFor(this)); // Its side of Ollie
            }
            Vector3 v = m_agent.velocity; v.y = 0f; // Real movement
            m_animator.speed = v.magnitude > 0.2f ? 1.4f : 0f; // Walks or holds the pose, like the boss
            Face(v.magnitude > 0.2f ? v : ollie - transform.position); // Looks where it goes
        }

        // Same swing as the boss: an arc fills on the floor, then it hits.
        IEnumerator Swing()
        {
            m_busy = true; // Standing
            m_agent.isStopped = true; m_agent.velocity = Vector3.zero; m_agent.ResetPath(); // Stop
            Vector3 aim = Flat(m_fight.Ollie.position - transform.position).normalized; // At Ollie
            m_animator.Play(m_attack, 0, 0f); m_animator.speed = 0f; // Spear up
            m_warning ??= new BossMoveset.Telegraph(transform.position.y + 0.04f); // Warning
            for (float t = 0f; t < k_windup; t += Time.deltaTime)
            {
                if (m_fight.Frozen) break; // Cut
                aim = Vector3.RotateTowards(aim, Flat(m_fight.Ollie.position - transform.position).normalized, 110f * Mathf.Deg2Rad * Time.deltaTime, 0f); // Follows her a little
                Face(aim); // Side
                m_warning.Arc(transform.position, aim, k_reach, k_angle, t / k_windup, k_warn); // Arc
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(10f, 28f, t / k_windup)); // Faster and faster
                SetColor(k_tint * Color.Lerp(Color.white, new Color(1f, 0.5f, 0.45f), pulse)); // Red flash
                yield return null;
            }
            m_warning.Hide(); SetColor(k_tint); // Swing
            if (!m_fight.Frozen)
            {
                m_animator.speed = 1.8f; // Down
                if (GameAudio.Instance) GameAudio.Instance.Play(SoundIds.CorrectorSwing, transform.position, 1f, 0.7f); // Whoosh
                yield return new WaitForSeconds(0.12f); // The spear reaches the arc
                Vector3 to = Flat(m_fight.Ollie.position - transform.position); // Where she is now
                if (!m_fight.Frozen && to.magnitude <= k_reach && Vector3.Angle(aim, to) <= k_angle * 0.5f) m_fight.HitOllie(transform.position, gameObject); // Got her
                yield return new WaitForSeconds(k_recover); // Open
            }
            m_animator.Play(m_walk, 0, 0f); // Back to walking
            m_busy = false; // Free
        }

        /// <summary>Any hit: it was false.</summary>
        public void TakeDamage(DamageInfo info)
        {
            if (m_gone || m_fight.Frozen) return; // Already gone
            FeelPopups.Show("<shake>¡Copia falsa!</shake>", transform.position + Vector3.up * 3.6f, BossFx.Pixel, 1.2f, 1.1f); // Not this one
            Burst(); // Pixels
        }

        /// <summary>Bursts into pixels.</summary>
        public void Burst()
        {
            if (m_gone) return; // Once
            m_gone = true; // Gone
            StopAllCoroutines(); m_warning?.Hide(); // No swing
            BossFx.Burst(transform.position + Vector3.up * 1.6f); // Pixels
            if (GameAudio.Instance) GameAudio.Instance.Play(SoundIds.EnemyErased, transform.position, 1f, 1.3f); // Pop
            m_fight.Forget(this); // One less
            Destroy(gameObject); // Bye
        }

        // Left or right on screen.
        void Face(Vector3 direction)
        {
            var cam = Camera.main; if (!cam) return; // No camera
            direction.y = 0f; Vector3 right = cam.transform.right; right.y = 0f; // Flat
            if (direction.sqrMagnitude > 0.0001f) { float side = Vector3.Dot(direction.normalized, right.normalized); if (Mathf.Abs(side) > 0.15f) m_left = side < 0f; } // Keeps the last side
            float sign = m_left ? -1f : 1f; // Mirror
            Vector3 s = m_rigScale; s.x *= sign; m_rig.localScale = s; // Drawing
            Vector3 p = m_rigPosition; p.x *= sign; m_rig.localPosition = p; // Its offset
        }

        // Tints every part.
        void SetColor(Color c) { foreach (var part in m_parts) if (part) part.color = new Color(c.r, c.g, c.b, part.color.a); }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; } // On the floor
    }
}
