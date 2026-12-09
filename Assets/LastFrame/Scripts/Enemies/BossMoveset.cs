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
    /// 05/12: El Reemplazo's fight choreography. The projectors stay the only way to hurt it (team choice 1/12, option A);
    /// this adds the boss's own attacks, every one warned on the floor before it lands so it can be read and dodged:
    ///  · Lanzazo (every phase): it stops, raises the spear (red flash + a red arc filling on the floor), then sweeps the arc.
    ///  · Lanza lanzada (phase 2+): if Ollie keeps her distance it aims (a line on the floor), locks the aim a moment before
    ///    and throws a copy of its spear in a straight line.
    ///  · Embestida (phase 3+): it lines up (wide line on the floor) and charges; hitting a wall leaves it dizzy for a moment,
    ///    the window to run to a projector.
    ///  · Phase 4 chains the lanzazo into a quick throw or charge.
    /// Between phases it roars (call clip): pushes Ollie back, shakes the camera and the guards come (BossReplacement).
    /// The fight starts when Ollie enters the arena or the boss spots her; the first time it plays a short intro.
    /// Lives on the boss next to BossReplacement, which hands it the brain while the fight is on.
    /// </summary>
    [RequireComponent(typeof(BossReplacement))] // Needs the boss
    public class BossMoveset : MonoBehaviour // Boss attacks and phases
    {
        enum Move { None, Sweep, Throw, Charge, Roar, Dizzy } // What it is doing now

        [Header("Fight start")]
        [Tooltip("Meters from the boss's start point that count as the arena: Ollie entering starts the fight.")]
        [SerializeField] float m_arenaRadius = 11.5f;
        [Tooltip("Farther than this the boss walks back to the arena and waits (it does not follow her across the set).")]
        [SerializeField] float m_leashRadius = 24f;
        [SerializeField] bool m_playIntro = true;
        [SerializeField, TextArea] string m_introCaption = "<b>EL REEMPLAZO</b>\n<size=70%>La copia que quiere quedarse con tu programa</size>";
        [SerializeField] string m_tip = "Proyecta un recuerdo (E) para hipnotizarlo y luego golpéalo";
        [SerializeField] string m_dizzyTip = "¡Está mareado! Corre a un proyector";
        [SerializeField] float m_openingGrace = 1.2f; // Seconds before the first attack

        [Header("Lanzazo (melee, every phase)")]
        [SerializeField] float m_sweepTrigger = 2.4f; // Starts the wind-up this close
        [SerializeField] float m_sweepRange = 2.9f; // Reach of the sweep
        [SerializeField] float m_sweepAngle = 140f; // Width of the arc
        [SerializeField] float[] m_sweepWindup = { 0.65f, 0.58f, 0.5f, 0.42f }; // Per phase
        [SerializeField] float m_sweepTurnSpeed = 110f; // Degrees per second it can follow her while winding up
        [SerializeField] float m_sweepRecover = 0.7f; // Open moment after the swing
        [SerializeField] float m_sweepKnockback = 2.2f; // Meters Ollie is pushed when hit

        [Header("Lanza lanzada (ranged, phase 2+)")]
        [SerializeField] int m_throwFromPhase = 1; // 0-based phase index
        [SerializeField] float m_throwMinDistance = 5.5f; // Only when she keeps away
        [SerializeField] float[] m_throwWindup = { 0.95f, 0.9f, 0.8f, 0.7f };
        [SerializeField] float m_throwLockBefore = 0.3f; // The aim stops following her this long before the throw
        [SerializeField] float m_throwSpeed = 17f;
        [SerializeField] float m_throwRange = 22f;
        [SerializeField] float m_throwHitRadius = 0.7f;
        [SerializeField] float m_throwCooldown = 3.6f;
        [SerializeField] float m_throwRecover = 0.6f;
        [SerializeField] float m_spearLength = 2.2f; // Meters

        [Header("Embestida (charge, phase 3+)")]
        [SerializeField] int m_chargeFromPhase = 2;
        [SerializeField] Vector2 m_chargeDistance = new Vector2(4f, 12f); // Min / max distance to Ollie
        [SerializeField] float[] m_chargeWindup = { 0.9f, 0.9f, 0.8f, 0.65f };
        [SerializeField] float m_chargeLockBefore = 0.3f;
        [SerializeField] float m_chargeSpeed = 13f;
        [SerializeField] float m_chargeLength = 13f;
        [SerializeField] float m_chargeHitRadius = 1.2f;
        [SerializeField] float m_chargeCooldown = 5.5f;
        [SerializeField] float m_dizzyTime = 1.8f; // After a wall: the window to reach a projector
        [SerializeField] float m_chargeRecover = 0.5f;

        [Header("Phase 4: combos")]
        [SerializeField] int m_comboFromPhase = 3;

        [Header("Roar between phases")]
        [SerializeField] float m_roarTime = 1.5f;
        [SerializeField] float m_roarPushRadius = 4.5f;
        [SerializeField] float m_roarPush = 3.5f;

        [Header("Look")]
        [SerializeField] Color m_warnColor = new Color(1f, 0.22f, 0.18f, 1f); // Floor warnings
        [SerializeField] Color m_flashColor = new Color(1f, 0.5f, 0.45f); // Boss flash while winding up

        BossReplacement m_boss; // Brain and health
        BossRigAnimator m_rig; // Animated drawing (optional)
        NavMeshAgent m_agent; // Movement
        Transform m_ollie; // Target
        PlayerHealth m_ollieHealth; // To stop when she is erased
        Vector3 m_arenaCenter; // Boss start point
        Move m_move; // Current move
        Coroutine m_moveRoutine; // Current move coroutine
        bool m_started, m_tipPending, m_dizzyTipShown; // Fight flags
        float m_nextDecision, m_nextRepath, m_sweepReady, m_throwReady, m_chargeReady; // Timers
        Telegraph m_telegraph; // Floor warning
        Sprite m_spearSprite; // Copy of the rig's spear for the throw
        readonly List<GameObject> m_spears = new List<GameObject>(); // Spears in flight

        /// <summary>05/12: another cinematic introduces the boss (BossEntrance), so the old name card is skipped.</summary>
        public void SkipIntro() => m_playIntro = false;

        /// <summary>True once the fight has started.</summary>
        public bool FightStarted => m_started;

        // ---------- New fight (BossInkFight picks the moves) ----------

        bool m_exposed; // Its attack already came out: it cannot block
        /// <summary>A move is playing.</summary>
        public bool IsBusy => m_move != Move.None;
        /// <summary>It crashed into something and cannot defend itself.</summary>
        public bool IsDizzy => m_move == Move.Dizzy;
        /// <summary>In the middle of an attack that already came out.</summary>
        public bool IsExposed => m_exposed || IsDizzy;

        /// <summary>Numbers of the new fight: longer charges, more time to hit it back.</summary>
        public void Tune(float chargeLength, float dizzyTime, float sweepRecover, string dizzyTip, float sweepWindup)
        {
            m_chargeLength = chargeLength; m_dizzyTime = dizzyTime; m_sweepRecover = sweepRecover; m_dizzyTip = dizzyTip; m_sweepWindup = new[] { sweepWindup }; // Replace the old ones
        }

        /// <summary>Swings the spear if Ollie is close. True if it started.</summary>
        public bool TrySweep()
        {
            if (IsBusy || !FindOllie() || Time.time < m_sweepReady || Flat(m_ollie.position - transform.position).magnitude > m_sweepTrigger) return false; // Not now
            if (!HasLineTo(m_ollie.position)) return false; // Not through a crate
            Begin(Move.Sweep, Sweep(false)); // Go
            return true;
        }

        /// <summary>Throws the spear if Ollie is far and in plain sight. True if it started.</summary>
        public bool TryThrow()
        {
            if (IsBusy || !FindOllie() || Time.time < m_throwReady || Flat(m_ollie.position - transform.position).magnitude < 2.2f || !HasLineTo(m_ollie.position)) return false; // Not now
            Begin(Move.Throw, Throw(false)); // Go
            return true;
        }

        /// <summary>Charges at Ollie if she is not too close and nothing is in between. True if it started.</summary>
        public bool TryCharge(float minDistance)
        {
            if (IsBusy || !FindOllie() || Flat(m_ollie.position - transform.position).magnitude < minDistance) return false; // Not now
            if (!HasLineTo(m_ollie.position)) return false; // Something in between
            if (NavMesh.Raycast(transform.position, transform.position + DirTo(m_ollie.position) * 2.5f, out _, NavMesh.AllAreas)) return false; // No room to run
            Begin(Move.Charge, Charge(false)); // Go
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
            m_arenaCenter = transform.position;
            if (m_rig) foreach (var sr in m_rig.GetComponentsInChildren<SpriteRenderer>(true)) if (sr.name.ToLowerInvariant().Contains("lanza")) m_spearSprite = sr.sprite;
        }

        void OnEnable() { if (m_boss) m_boss.OnPhaseChanged += HandlePhase; }
        void OnDisable() { if (m_boss) m_boss.OnPhaseChanged -= HandlePhase; Interrupt(); }

        void OnDestroy()
        {
            foreach (var s in m_spears) if (s) Destroy(s);
            m_telegraph?.Destroy();
        }

        /// <summary>Called by BossReplacement every frame it is free (not stunned, not watching a memory).
        /// Returns true while the fight drives the boss (EnemyAI's patrol/chase is skipped).</summary>
        public bool TickFight()
        {
            if (!FindOllie()) return false;
            if (!m_started && (!LastFrame.Level.BossGate.IsOpen || !BossEntrance.Ready)) { Stop(); return true; } // 05/12: waits behind the arena door until every guard is erased, then for its entrance
            if (!m_started) { if (!ShouldStart()) return false; StartFight(); }
            if (m_tipPending && !CinematicDirector.IsPlaying) { m_tipPending = false; ScreenToast.Show(m_tip.Replace("(E)", KeyIcons.E), new Color(1f, 0.85f, 0.4f), 3.5f); }
            if (m_move != Move.None) return true; // A move is playing
            if (m_ollieHealth && m_ollieHealth.IsDead) { Stop(); return true; } // She is erased: stand

            Vector3 toOllie = Flat(m_ollie.position - transform.position);
            if (Flat(m_ollie.position - m_arenaCenter).magnitude > m_leashRadius) { WalkTo(m_arenaCenter, m_boss.PhaseChaseSpeed * 0.6f); return true; } // She left: back to the arena

            m_boss.KeepHunting(m_ollie); // "!" state, HUD eye and the chase tint
            if (Time.time >= m_nextDecision && Decide(toOllie.magnitude)) return true;
            WalkTo(m_ollie.position, m_boss.PhaseChaseSpeed); // Close in
            return true;
        }

        /// <summary>Cancels the move playing now (a projector draws the boss, it is stunned or beaten).</summary>
        public void Interrupt()
        {
            if (m_moveRoutine != null) StopCoroutine(m_moveRoutine);
            m_moveRoutine = null; m_move = Move.None; m_exposed = false;
            m_telegraph?.Hide();
            if (m_rig) m_rig.StopPerforming();
        }

        // ---------- Decisions ----------

        bool Decide(float distance)
        {
            int phase = Mathf.Max(0, m_boss.PhaseIndex);
            bool canSweep = distance <= m_sweepTrigger && Time.time >= m_sweepReady;
            bool canThrow = phase >= m_throwFromPhase && distance >= m_throwMinDistance && Time.time >= m_throwReady;
            bool canCharge = phase >= m_chargeFromPhase && distance >= m_chargeDistance.x && distance <= m_chargeDistance.y && Time.time >= m_chargeReady;
            if (canSweep) { Begin(Move.Sweep, Sweep(false)); return true; }
            if ((canThrow || canCharge) && !HasLineTo(m_ollie.position)) return false; // Something in between: walk around it
            if (canThrow && canCharge) { if (Random.value < 0.5f) canThrow = false; else canCharge = false; } // Mix them up
            if (canCharge && NavMesh.Raycast(transform.position, m_ollie.position, out _, NavMesh.AllAreas)) canCharge = false; // A shelf corner in the way: it would slam into it at once
            if (canThrow) { Begin(Move.Throw, Throw(false)); return true; }
            if (canCharge) { Begin(Move.Charge, Charge(false)); return true; }
            return false;
        }

        bool ShouldStart()
        {
            if (m_boss.State == EnemyState.Chase) return true; // It spotted her
            return Flat(m_ollie.position - m_arenaCenter).magnitude <= m_arenaRadius; // She walked into the arena
        }

        void StartFight()
        {
            m_started = true;
            m_nextDecision = Time.time + m_openingGrace;
            m_tipPending = true;
            m_boss.KeepHunting(m_ollie);
            if (m_playIntro && CinematicDirector.Instance) CinematicDirector.Play(Intro());
            Debug.Log("[BossMoveset] fight started", this);
        }

        // Camera on the boss, the call pose and its name (the level is paused while it plays).
        IEnumerator Intro()
        {
            var director = CinematicDirector.Instance;
            if (m_rig) { m_rig.UseUnscaledTime(true); m_rig.Perform(m_rig.CallState, 999f, 1f); }
            yield return director.ShotOf(transform.position, m_introCaption, 2.6f, 1.35f, -1f, 1.7f); // Whole body in frame (it is ~3 m tall)
            if (m_rig) { m_rig.StopPerforming(); m_rig.UseUnscaledTime(false); }
        }

        void HandlePhase(int phase)
        {
            if (phase <= 0 || !m_started || m_boss.IsDefeated || m_boss.InkFight) return; // Phase 1 is the start
            Interrupt();
            Begin(Move.Roar, Roar());
            m_sweepReady = m_throwReady = m_chargeReady = 0f; // New phase: everything ready after the roar
        }

        // ---------- Moves ----------

        // Lanzazo: hold the spear up while a red arc fills on the floor, then sweep it.
        IEnumerator Sweep(bool combo)
        {
            Stop();
            float windup = Windup(m_sweepWindup) * (combo ? 0.8f : 1f);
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
            Sound(SoundIds.CorrectorSwing, 0.7f);
            yield return new WaitForSeconds(0.12f); // Spear reaches the arc
            Vector3 to = Flat(m_ollie.position - transform.position);
            if (to.magnitude <= m_sweepRange && Vector3.Angle(aim, to) <= m_sweepAngle * 0.5f) HitOllie(to.normalized, m_sweepKnockback);
            else Feel(false);
            yield return new WaitForSeconds(m_sweepRecover);
            m_sweepReady = Time.time + m_boss.PhaseAttackCooldown * 1.1f;
            int phase = Mathf.Max(0, m_boss.PhaseIndex);
            float distance = Flat(m_ollie.position - transform.position).magnitude;
            if (!combo && phase >= m_comboFromPhase && distance > m_sweepTrigger) // Phase 4: she dodged back, it follows up at once
            {
                bool sight = HasLineTo(m_ollie.position);
                bool chargeLine = distance >= m_chargeDistance.x && !NavMesh.Raycast(transform.position, m_ollie.position, out _, NavMesh.AllAreas);
                if (chargeLine && (Random.value < 0.5f || !sight)) { m_move = Move.Charge; yield return Charge(true); yield break; }
                if (sight) { m_move = Move.Throw; yield return Throw(true); yield break; }
                Debug.Log($"[BossMoveset] combo skipped: no clear line to Ollie ({distance:0.0} m)", this);
            }
            End();
        }

        // Lanza lanzada: aim line on the floor, the aim locks, a copy of the spear flies straight.
        IEnumerator Throw(bool combo)
        {
            Stop();
            float windup = Windup(m_throwWindup) * (combo ? 0.7f : 1f);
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
        IEnumerator Charge(bool combo)
        {
            Stop();
            float windup = Windup(m_chargeWindup) * (combo ? 0.75f : 1f);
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

        // Between phases: call pose, camera shake, Ollie pushed back (the guards come from BossReplacement).
        IEnumerator Roar()
        {
            Stop();
            if (m_rig) m_rig.Perform(m_rig.CallState, m_roarTime, 1f);
            if (GameFeelDirector.Instance) GameFeelDirector.Instance.BossRoar(transform.position);
            Vector3 to = Flat(m_ollie.position - transform.position);
            if (to.magnitude <= m_roarPushRadius) StartCoroutine(Push(to.sqrMagnitude > 0.01f ? to.normalized : -transform.forward, m_roarPush));
            yield return new WaitForSeconds(m_roarTime);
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
            m_nextDecision = Time.time + 0.15f; // A breath before the next decision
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
