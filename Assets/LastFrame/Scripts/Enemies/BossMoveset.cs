using System.Collections; // Coroutines (each move is one)
using System.Collections.Generic; // Spears in flight
using LastFrame.Audio; // GameAudio, SoundIds
using LastFrame.Core; // IDamageable, DamageInfo
using LastFrame.GameFeel; // CinematicDirector, GameFeelDirector, ScreenToast
using LastFrame.Player; // PlayerMovement, PlayerHealth
using UnityEngine; // MonoBehaviour
using UnityEngine.AI; // NavMeshAgent, NavMesh

namespace LastFrame.Enemies // Enemy scripts of Last Frame
{
    /// <summary>
    /// 05/12: El Reemplazo's attacks, every one warned on the floor before it lands so it can be read and dodged:
    ///  · Lanzazo: it stops, raises the spear (red flash + a red arc filling on the floor), then sweeps the arc.
    ///  · Lanza lanzada: it aims (a line on the floor), locks the aim a moment before and throws a copy of its spear in a straight line.
    ///  · Embestida: it lines up (wide line on the floor) and charges; hitting a wall leaves it dizzy for a moment.
    /// BossInkFight decides when (TrySweep, TryThrow, TryCharge); the wind-ups get shorter in each act.
    /// Lives on the boss next to BossReplacement.
    /// </summary>
    [RequireComponent(typeof(BossReplacement))] // Needs the boss
    public class BossMoveset : MonoBehaviour // Boss attacks
    {
        enum Move { None, Sweep, Throw, Charge, Dizzy } // What it is doing now

        [Header("Dizzy")]
        [SerializeField] string m_dizzyTip = "¡Chocó! <bounce>¡Pégale ahora!</bounce>"; // Shown once

        [Header("Lanzazo (melee)")]
        [SerializeField] float m_sweepTrigger = 2.4f; // Starts the wind-up this close
        [SerializeField] float m_sweepRange = 2.9f; // Reach of the sweep
        [SerializeField] float m_sweepAngle = 140f; // Width of the arc
        [SerializeField] float[] m_sweepWindup = { 0.65f, 0.58f, 0.5f, 0.42f }; // Per act
        [SerializeField] float m_sweepTurnSpeed = 110f; // Degrees per second it can follow her while winding up
        [SerializeField] float m_sweepRecover = 0.7f; // Open moment after the swing
        [SerializeField] float m_sweepKnockback = 2.2f; // Meters Ollie is pushed when hit

        [Header("Lanza lanzada (ranged)")]
        [SerializeField] float[] m_throwWindup = { 0.95f, 0.9f, 0.8f, 0.7f };
        [SerializeField] float m_throwLockBefore = 0.3f; // The aim stops following her this long before the throw
        [SerializeField] float m_throwSpeed = 17f;
        [SerializeField] float m_throwRange = 22f;
        [SerializeField] float m_throwHitRadius = 0.7f;
        [SerializeField] float m_throwCooldown = 3.6f;
        [SerializeField] float m_throwRecover = 0.6f;
        [SerializeField] float m_spearLength = 2.2f; // Meters

        [Header("Embestida (charge)")]
        [SerializeField] float[] m_chargeWindup = { 0.9f, 0.9f, 0.8f, 0.65f };
        [SerializeField] float m_chargeLockBefore = 0.3f;
        [SerializeField] float m_chargeSpeed = 13f;
        [SerializeField] float m_chargeLength = 13f;
        [SerializeField] float m_chargeHitRadius = 1.2f;
        [SerializeField] float m_chargeCooldown = 5.5f;
        [SerializeField] float m_dizzyTime = 1.8f; // After a wall: the window to hit it
        [SerializeField] float m_chargeRecover = 0.5f;

        [Header("Look")]
        [SerializeField] Color m_warnColor = new Color(1f, 0.22f, 0.18f, 1f); // Floor warnings
        [SerializeField] Color m_flashColor = new Color(1f, 0.5f, 0.45f); // Boss flash while winding up

        BossReplacement m_boss; // Brain and health
        BossRigAnimator m_rig; // Animated drawing (optional)
        NavMeshAgent m_agent; // Movement
        Transform m_ollie; // Target
        PlayerHealth m_ollieHealth; // To stop when she is erased
        Move m_move; // Current move
        Coroutine m_moveRoutine; // Current move coroutine
        bool m_dizzyTipShown; // The dizzy tip was shown
        float m_nextRepath, m_sweepReady, m_throwReady, m_chargeReady; // Timers
        Telegraph m_telegraph; // Floor warning
        Sprite m_spearSprite; // Copy of the rig's spear for the throw
        readonly List<GameObject> m_spears = new List<GameObject>(); // Spears in flight

        // ---------- BossInkFight picks the moves ----------

        bool m_exposed; // Its attack already came out: it cannot block
        /// <summary>A move is playing.</summary>
        public bool IsBusy => m_move != Move.None;
        /// <summary>It crashed into something and cannot defend itself.</summary>
        public bool IsDizzy => m_move == Move.Dizzy;
        /// <summary>In the middle of an attack that already came out.</summary>
        public bool IsExposed => m_exposed || IsDizzy;

        /// <summary>Numbers of the fight: longer charges, more time to hit it back.</summary>
        public void Tune(float chargeLength, float dizzyTime, float sweepRecover, string dizzyTip, float sweepWindup)
        {
            m_chargeLength = chargeLength; m_dizzyTime = dizzyTime; m_sweepRecover = sweepRecover; m_dizzyTip = dizzyTip; m_sweepWindup = new[] { sweepWindup }; // Replace the Inspector ones
        }

        /// <summary>Swings the spear if Ollie is close. True if it started.</summary>
        public bool TrySweep()
        {
            if (IsBusy || !FindOllie() || Time.time < m_sweepReady || Flat(m_ollie.position - transform.position).magnitude > m_sweepTrigger) return false; // Not now
            if (!HasLineTo(m_ollie.position)) return false; // Not through a crate
            Begin(Move.Sweep, Sweep()); // Go
            return true;
        }

        /// <summary>Throws the spear if Ollie is far and in plain sight. True if it started.</summary>
        public bool TryThrow()
        {
            if (IsBusy || !FindOllie() || Time.time < m_throwReady || Flat(m_ollie.position - transform.position).magnitude < 2.2f || !HasLineTo(m_ollie.position)) return false; // Not now
            Begin(Move.Throw, Throw()); // Go
            return true;
        }

        /// <summary>Charges at Ollie if she is not too close and nothing is in between. True if it started.</summary>
        public bool TryCharge(float minDistance)
        {
            if (IsBusy || !FindOllie() || Flat(m_ollie.position - transform.position).magnitude < minDistance) return false; // Not now
            if (!HasLineTo(m_ollie.position)) return false; // Something in between
            if (NavMesh.Raycast(transform.position, transform.position + DirTo(m_ollie.position) * 2.5f, out _, NavMesh.AllAreas)) return false; // No room to run
            Begin(Move.Charge, Charge()); // Go
            return true;
        }

        /// <summary>Walks to a point.</summary>
        public void Walk(Vector3 point, float speed) { if (!IsBusy) WalkTo(point, speed); } // Not during a move
        /// <summary>Stands still.</summary>
        public void Halt() => Stop(); // No path

        void Awake()
        {
            m_boss = GetComponent<BossReplacement>();
            m_rig = GetComponentInChildren<BossRigAnimator>(true);
            m_agent = GetComponent<NavMeshAgent>();
            if (m_rig) foreach (var sr in m_rig.GetComponentsInChildren<SpriteRenderer>(true)) if (sr.name.ToLowerInvariant().Contains("lanza")) m_spearSprite = sr.sprite;
        }

        void OnDisable() => Interrupt(); // No move left half done

        void OnDestroy()
        {
            foreach (var s in m_spears) if (s) Destroy(s);
            m_telegraph?.Destroy();
        }

        /// <summary>Cancels the move playing now (it is blinded, between acts or beaten).</summary>
        public void Interrupt()
        {
            if (m_moveRoutine != null) StopCoroutine(m_moveRoutine);
            m_moveRoutine = null; m_move = Move.None; m_exposed = false;
            m_telegraph?.Hide();
            if (m_rig) m_rig.StopPerforming();
        }

        // ---------- Moves ----------

        // Lanzazo: hold the spear up while a red arc fills on the floor, then sweep it.
        IEnumerator Sweep()
        {
            Stop();
            float windup = Windup(m_sweepWindup);
            Vector3 aim = DirTo(m_ollie.position);
            if (m_rig) m_rig.Perform(m_rig.AttackState, windup + 1f, 0f, 0f); // Spear up, held
            for (float t = 0f; t < windup; t += Time.deltaTime)
            {
                aim = Vector3.RotateTowards(aim, DirTo(m_ollie.position), m_sweepTurnSpeed * Mathf.Deg2Rad * Time.deltaTime, 0f); // Follows her a little
                Face(aim);
                Warn().Arc(transform.position, aim, m_sweepRange, m_sweepAngle, t / windup, m_warnColor);
                Flash(t / windup);
                yield return null;
            }
            m_telegraph.Hide(); Flash(-1f);
            m_exposed = true; // Out of guard
            if (m_rig) m_rig.SetMoveSpeed(1.8f); // Swing
            if (GameAudio.Instance && GameAudio.Instance.Has(SoundIds.BossAttack)) Sound(SoundIds.BossAttack, 1f); else Sound(SoundIds.CorrectorSwing, 0.7f); // Its own spear sound (09/12)
            yield return new WaitForSeconds(0.12f); // Spear reaches the arc
            Vector3 to = Flat(m_ollie.position - transform.position);
            if (to.magnitude <= m_sweepRange && Vector3.Angle(aim, to) <= m_sweepAngle * 0.5f) HitOllie(to.normalized, m_sweepKnockback);
            else Feel(false);
            yield return new WaitForSeconds(m_sweepRecover);
            m_sweepReady = Time.time + m_boss.PhaseAttackCooldown * 1.1f;
            End();
        }

        // Lanza lanzada: aim line on the floor, the aim locks, a copy of the spear flies straight.
        IEnumerator Throw()
        {
            Stop();
            float windup = Windup(m_throwWindup);
            Vector3 aim = DirTo(m_ollie.position);
            if (m_rig) m_rig.Perform(m_rig.AttackState, windup + 1f, 0f, 0f);
            Sound(SoundIds.EnemyAlert, 0.8f);
            for (float t = 0f; t < windup; t += Time.deltaTime)
            {
                if (t < windup - m_throwLockBefore) aim = DirTo(m_ollie.position); // Locked at the end
                Face(aim);
                Vector3 start = transform.position + aim * 0.6f;
                Warn().Line(start, aim, ClearDistance(start + Vector3.up, aim, m_throwRange), 0.9f, t / windup, m_warnColor);
                Flash(t / windup);
                yield return null;
            }
            m_telegraph.Hide(); Flash(-1f);
            m_exposed = true; // Out of guard
            if (m_rig) m_rig.SetMoveSpeed(1.8f);
            Sound(SoundIds.PenShot, 0.55f);
            StartCoroutine(FlySpear(transform.position + aim * 0.8f + Vector3.up * 1.1f, aim));
            yield return new WaitForSeconds(m_throwRecover);
            m_throwReady = Time.time + m_throwCooldown * (m_boss.PhaseAttackCooldown / 1.2f);
            End();
        }

        // Embestida: wide line on the floor, then a straight charge; into a wall = dizzy.
        IEnumerator Charge()
        {
            Stop();
            float windup = Windup(m_chargeWindup);
            Vector3 aim = DirTo(m_ollie.position);
            if (m_rig) m_rig.Perform(m_rig.AttackState, windup + 0.2f, 0f, 0f);
            Sound(SoundIds.EnemyAlert, 0.6f);
            float length = m_chargeLength; bool wall = false;
            for (float t = 0f; t < windup; t += Time.deltaTime)
            {
                if (t < windup - m_chargeLockBefore) aim = DirTo(m_ollie.position);
                Face(aim);
                wall = NavMesh.Raycast(transform.position, transform.position + aim * m_chargeLength, out var navHit, NavMesh.AllAreas);
                length = wall ? navHit.distance : m_chargeLength;
                Warn().Line(transform.position, aim, length + 0.6f, 1.6f, t / windup, m_warnColor);
                Flash(t / windup);
                yield return null;
            }
            m_telegraph.Hide(); Flash(-1f);
            m_exposed = true; // Out of guard
            if (m_rig) m_rig.Perform(m_rig.WalkState, 3f, 3f);
            Sound(SoundIds.BossDash, 1f); // The charge starts (09/12)
            bool hit = false; float travelled = 0f;
            while (travelled < length - 0.05f)
            {
                float step = Mathf.Min(m_chargeSpeed * Time.deltaTime, length - travelled);
                Vector3 before = transform.position;
                if (m_agent && m_agent.isOnNavMesh) m_agent.Move(aim * step); else transform.position += aim * step;
                float moved = Flat(transform.position - before).magnitude;
                travelled += step;
                transform.rotation = Quaternion.LookRotation(aim);
                Vector3 to = Flat(m_ollie.position - transform.position);
                if (!hit && to.magnitude <= m_chargeHitRadius) { hit = true; Vector3 side = Vector3.Cross(Vector3.up, aim); HitOllie((Vector3.Dot(to, side) >= 0f ? side : -side) + aim * 0.5f, 2.6f); }
                if (moved < step * 0.3f) { wall = true; break; } // Blocked earlier than planned
                yield return null;
            }
            if (wall)
            {
                Feel(true); Sound(SoundIds.PropBox, 0.7f);
                foreach (var c in Physics.OverlapSphere(transform.position + aim * 1.2f + Vector3.up, 1.6f)) { var box = c.GetComponentInParent<InkBreakable>(); if (box) box.Smash(); } // 05/12: crates in the way burst
                m_move = Move.Dizzy;
                if (m_rig) m_rig.Perform(m_rig.StunnedState, m_dizzyTime, 1f);
                if (!m_dizzyTipShown) { m_dizzyTipShown = true; ScreenToast.Show(m_dizzyTip, new Color(0.6f, 0.75f, 1f), 2.2f); }
                yield return new WaitForSeconds(m_dizzyTime);
            }
            else yield return new WaitForSeconds(m_chargeRecover);
            m_chargeReady = Time.time + m_chargeCooldown * (m_boss.PhaseAttackCooldown / 1.2f);
            End();
        }

        // ---------- Spear ----------

        IEnumerator FlySpear(Vector3 start, Vector3 aim)
        {
            var go = new GameObject("Lanza lanzada (jefe)");
            m_spears.Add(go);
            go.transform.position = start;
            var cam = Camera.main;
            if (cam) // Faces the camera like every drawing, tip along the throw as seen on screen
            {
                float screenAngle = Mathf.Atan2(Vector3.Dot(aim, cam.transform.right), Vector3.Dot(aim, cam.transform.up)) * Mathf.Rad2Deg; // Clockwise from screen up
                go.transform.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, -screenAngle); // 08/12: the spear is drawn straight up in the rig (it flew turned 45 degrees)
            }
            if (m_spearSprite)
            {
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = m_spearSprite; sr.sortingOrder = 50;
                float diag = m_spearSprite.bounds.size.magnitude; if (diag > 0.001f) go.transform.localScale = Vector3.one * (m_spearLength / diag);
            }
            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.18f; trail.startWidth = 0.35f; trail.endWidth = 0f; trail.minVertexDistance = 0.1f;
            var shader = Shader.Find("Sprites/Default"); if (shader) trail.sharedMaterial = new Material(shader);
            trail.startColor = new Color(1f, 0.9f, 0.9f, 0.8f); trail.endColor = new Color(m_warnColor.r, m_warnColor.g, m_warnColor.b, 0f);

            float range = ClearDistance(new Vector3(start.x, transform.position.y + 1.1f, start.z), aim, m_throwRange);
            float flown = 0f; bool hit = false;
            while (flown < range && go)
            {
                float step = m_throwSpeed * Time.deltaTime;
                Vector3 a = go.transform.position; Vector3 b = a + aim * Mathf.Min(step, range - flown);
                go.transform.position = b; flown += step;
                if (!hit && m_ollie && DistanceToSegment(Flat(m_ollie.position), Flat(a), Flat(b)) <= m_throwHitRadius) { hit = true; HitOllie(aim, 1.6f); break; }
                yield return null;
            }
            if (!hit) Feel(false); // Sticks in the wall
            for (float t = 0f; t < 0.6f && go; t += Time.deltaTime) yield return null; // Stays a moment
            m_spears.Remove(go);
            if (go) Destroy(go);
        }

        // ---------- Helpers ----------

        void Begin(Move move, IEnumerator routine)
        {
            m_move = move;
            m_moveRoutine = StartCoroutine(routine);
        }

        void End()
        {
            m_move = Move.None; m_moveRoutine = null; m_exposed = false;
            if (m_agent && m_agent.isOnNavMesh) m_agent.isStopped = false;
        }

        void Stop()
        {
            if (m_agent && m_agent.isOnNavMesh) { m_agent.isStopped = true; m_agent.ResetPath(); m_agent.velocity = Vector3.zero; }
        }

        void WalkTo(Vector3 point, float speed)
        {
            if (!m_agent || !m_agent.isOnNavMesh || Time.time < m_nextRepath) return;
            m_nextRepath = Time.time + 0.15f;
            m_agent.isStopped = false; m_agent.speed = speed; m_agent.SetDestination(point);
        }

        void Face(Vector3 aim)
        {
            if (aim.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(aim), 12f * Time.deltaTime);
            if (m_rig) m_rig.Face(aim);
        }

        // Red pulse that gets faster toward the end of the wind-up (k < 0 clears it).
        void Flash(float k)
        {
            if (!m_rig) return;
            if (k < 0f) { m_rig.SetFlash(Color.white); return; }
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(10f, 28f, k));
            m_rig.SetFlash(Color.Lerp(Color.white, m_flashColor, pulse * Mathf.Lerp(0.4f, 1f, k)));
        }

        float Windup(float[] perPhase)
        {
            if (perPhase == null || perPhase.Length == 0) return 0.6f;
            return perPhase[Mathf.Clamp(m_boss.PhaseIndex, 0, perPhase.Length - 1)];
        }

        void HitOllie(Vector3 pushDir, float push)
        {
            if (!m_ollie || (m_ollieHealth && m_ollieHealth.IsDead)) return;
            var damageable = m_ollie.GetComponentInParent<IDamageable>();
            damageable?.TakeDamage(new DamageInfo { Type = DamageType.Corrector, Amount = 1, HitPoint = m_ollie.position, Origin = transform.position, Source = gameObject });
            Sound(SoundIds.EnemyAttack, 0.8f);
            Feel(true);
            if (!(m_ollieHealth && m_ollieHealth.IsDead)) StartCoroutine(Push(Flat(pushDir).normalized, push));
        }

        // Slides Ollie through her CharacterController (walls stop her) over a short time.
        IEnumerator Push(Vector3 dir, float meters)
        {
            var cc = m_ollie ? m_ollie.GetComponent<CharacterController>() : null;
            if (!cc) yield break;
            const float time = 0.22f;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                if (!cc || !cc.enabled) yield break;
                float k = 1f - t / time; // Strong first, then eases
                cc.Move(dir * (meters * 2f / time) * k * Time.deltaTime);
                yield return null;
            }
        }

        void Feel(bool heavy)
        {
            if (GameFeelDirector.Instance) GameFeelDirector.Instance.BossImpact(transform.position, heavy);
        }

        void Sound(string id, float pitch)
        {
            if (GameAudio.Instance) GameAudio.Instance.Play(id, transform.position, 1f, pitch);
        }

        Telegraph Warn() => m_telegraph ??= new Telegraph(transform.position.y + 0.04f);

        bool FindOllie()
        {
            if (m_ollie) return true;
            var movement = FindAnyObjectByType<PlayerMovement>();
            if (!movement) return false;
            m_ollie = movement.transform;
            m_ollieHealth = movement.GetComponent<PlayerHealth>();
            return true;
        }

        Vector3 DirTo(Vector3 point) { Vector3 d = Flat(point - transform.position); return d.sqrMagnitude > 0.0001f ? d.normalized : transform.forward; }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        // Clear line at chest height between the boss and a point (ignores the boss, Ollie and triggers).
        bool HasLineTo(Vector3 point)
        {
            Vector3 from = transform.position + Vector3.up; Vector3 to = new Vector3(point.x, from.y, point.z);
            return ClearDistance(from, (to - from).normalized, Vector3.Distance(from, to)) >= Vector3.Distance(from, to) - 0.3f;
        }

        // Meters a straight line travels at this height before a solid collider (the boss and Ollie do not block).
        float ClearDistance(Vector3 from, Vector3 dir, float max)
        {
            float best = max;
            foreach (var h in Physics.RaycastAll(from, dir, max, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                if (m_ollie && h.collider.transform.IsChildOf(m_ollie)) continue;
                if (h.distance < best) best = h.distance;
            }
            return best;
        }

        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a; float len = ab.sqrMagnitude;
            float t = len > 0.0001f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / len) : 0f;
            return Vector3.Distance(p, a + ab * t);
        }

        // ---------- Floor warning ----------

        // A flat mesh on the floor (Sprites/Default: unlit, transparent, vertex colours): a faint full shape and a stronger part that fills up.
        internal class Telegraph
        {
            readonly GameObject m_go; readonly Mesh m_mesh; readonly MeshRenderer m_renderer; readonly float m_y;
            readonly List<Vector3> m_v = new List<Vector3>(); readonly List<Color> m_c = new List<Color>(); readonly List<int> m_t = new List<int>();

            public Telegraph(float y)
            {
                m_y = y;
                m_go = new GameObject("Aviso de ataque (jefe)");
                m_mesh = new Mesh { name = "BossTelegraph" }; m_mesh.MarkDynamic();
                m_go.AddComponent<MeshFilter>().sharedMesh = m_mesh;
                m_renderer = m_go.AddComponent<MeshRenderer>();
                var shader = Shader.Find("Sprites/Default");
                if (shader) m_renderer.sharedMaterial = new Material(shader) { name = "BossTelegraph (auto)", renderQueue = 2950 };
                m_renderer.sortingOrder = -40; // Under the sprites
                m_renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; m_renderer.receiveShadows = false;
                m_go.SetActive(false);
            }

            public void Arc(Vector3 center, Vector3 forward, float radius, float angle, float fill, Color color)
            {
                Begin();
                Fan(center, forward, radius, angle, Fade(color, 0.2f));
                Fan(center, forward, radius * Mathf.Clamp01(fill), angle, Fade(color, 0.55f));
                Edge(center, forward, radius, angle, Fade(color, 0.85f));
                Apply();
            }

            public void Line(Vector3 start, Vector3 dir, float length, float width, float fill, Color color)
            {
                Begin();
                Quad(start, dir, length, width, Fade(color, 0.28f));
                Quad(start, dir, length * Mathf.Clamp01(fill), width * 0.8f, Fade(color, 0.6f));
                Quad(start, dir, length, 0.1f, Fade(color, 0.95f)); // Bright centre stripe: the exact path
                Apply();
            }

            public void Hide() { if (m_go) m_go.SetActive(false); }
            public void Destroy() { if (m_go) Object.Destroy(m_go); }

            void Begin() { m_v.Clear(); m_c.Clear(); m_t.Clear(); if (!m_go.activeSelf) m_go.SetActive(true); }
            void Apply() { m_mesh.Clear(); m_mesh.SetVertices(m_v); m_mesh.SetColors(m_c); m_mesh.SetTriangles(m_t, 0); m_mesh.RecalculateBounds(); }
            static Color Fade(Color c, float a) { c.a = a; return c; }
            Vector3 P(Vector3 p) => new Vector3(p.x, m_y, p.z);

            void Fan(Vector3 c, Vector3 fwd, float r, float angle, Color col)
            {
                if (r <= 0.01f) return;
                const int seg = 24; int start = m_v.Count;
                m_v.Add(P(c)); m_c.Add(col);
                for (int i = 0; i <= seg; i++) { float a = -angle * 0.5f + angle * i / seg; m_v.Add(P(c + Quaternion.Euler(0f, a, 0f) * fwd * r)); m_c.Add(col); }
                for (int i = 0; i < seg; i++) { m_t.Add(start); m_t.Add(start + i + 1); m_t.Add(start + i + 2); }
            }

            void Edge(Vector3 c, Vector3 fwd, float r, float angle, Color col)
            {
                const int seg = 24; const float w = 0.08f; int start = m_v.Count;
                for (int i = 0; i <= seg; i++)
                {
                    float a = -angle * 0.5f + angle * i / seg; Vector3 d = Quaternion.Euler(0f, a, 0f) * fwd;
                    m_v.Add(P(c + d * (r - w))); m_c.Add(col); m_v.Add(P(c + d * r)); m_c.Add(col);
                }
                for (int i = 0; i < seg; i++) { int k = start + i * 2; m_t.Add(k); m_t.Add(k + 1); m_t.Add(k + 3); m_t.Add(k); m_t.Add(k + 3); m_t.Add(k + 2); }
            }

            void Quad(Vector3 s, Vector3 dir, float len, float w, Color col)
            {
                if (len <= 0.01f) return;
                Vector3 side = Vector3.Cross(Vector3.up, dir).normalized * (w * 0.5f); Vector3 e = s + dir * len; int k = m_v.Count;
                m_v.Add(P(s - side)); m_v.Add(P(s + side)); m_v.Add(P(e + side)); m_v.Add(P(e - side));
                for (int i = 0; i < 4; i++) m_c.Add(col);
                m_t.Add(k); m_t.Add(k + 1); m_t.Add(k + 2); m_t.Add(k); m_t.Add(k + 2); m_t.Add(k + 3);
            }
        }
    }
}
