using System; // Action delegates for events
using LastFrame.Core; // DamageInfo
using UnityEngine; // MonoBehaviour, SpriteRenderer

namespace LastFrame.Enemies // Enemy scripts of Last Frame
{
    /// <summary>
    /// El Reemplazo, the boss of set 5 (issues #11 and #12). GDD: derives from EnemyAI, with more health and its own phases,
    /// and a health bar in the HUD. It patrols, hears, smells and chases like any enemy (Liskov), but a hit does not erase it:
    /// it loses health, and below each threshold it enters a new phase (faster, hits more often).
    /// The design of phases and attacks is pending team approval (#11): every value here is a provisional Inspector field.
    /// Team choice (1/12): option A, projectors. Ollie plays a memory on a BossProjector; the boss walks to the screen,
    /// stands hypnotized (stunned) and only then can take one hit. Each projector is one hit and one phase.
    /// </summary>
    public class BossReplacement : EnemyAI // The Replacement
    {
        [Serializable]
        public class Phase // One phase of the fight
        {
            public string Name = "Fase"; // Shown in the debug label / HUD
            [Range(0f, 1f)] public float StartsBelowHealth = 1f; // Phase starts when health / max <= this
            public float ChaseSpeed = 3.5f; // Chase speed in this phase
            public float AttackCooldown = 1.2f; // Seconds between eraser hits in this phase
            [Min(0)] public int Reinforcements = 0; // Guards called toward Ollie when the phase starts
        }

        [Header("Boss")] // Inspector group title
        [SerializeField, Min(1)] int m_maxHealth = 4; // One per projector (option A)
        [Tooltip("Seconds without taking damage after a hit (so one burst does not empty the bar).")]
        [SerializeField] float m_hitInvulnerability = 0.8f; // Grace time
        [Tooltip("On = only takes damage while stunned (projectors proposal). Off = every ink drop or corrector hit counts.")]
        [SerializeField] bool m_onlyVulnerableWhenStunned = true; // Option A (chosen)
        [Tooltip("On = a hit while stunned wakes it up (one hit per projector).")]
        [SerializeField] bool m_oneHitPerStun = true; // Each memory buys exactly one hit
        [Tooltip("Meters from the screen where it stops to watch the memory.")]
        [SerializeField] float m_watchDistance = 2.2f; // Stops in front of the projection
        [Tooltip("Seconds it may walk toward a projection before it gives up and watches from where it is.")]
        [SerializeField] float m_watchWalkTimeout = 7f; // Never stuck walking forever
        [SerializeField] Phase[] m_phases = // Provisional values (balance in playtests)
        {
            new Phase { Name = "Ensayo", StartsBelowHealth = 1f, ChaseSpeed = 3.5f, AttackCooldown = 1.2f, Reinforcements = 0 }, // Like a guard
            new Phase { Name = "Copia", StartsBelowHealth = 0.75f, ChaseSpeed = 3.9f, AttackCooldown = 1.05f, Reinforcements = 1 }, // Calls one guard
            new Phase { Name = "Doble", StartsBelowHealth = 0.5f, ChaseSpeed = 4.3f, AttackCooldown = 0.9f, Reinforcements = 2 }, // Calls two guards
            new Phase { Name = "Corte final", StartsBelowHealth = 0.25f, ChaseSpeed = 4.7f, AttackCooldown = 0.8f, Reinforcements = 3 }, // Still slower than running Ollie (6)
        };
        [Tooltip("Spawned where it is defeated (GDD: the last tape, the first frame of her new show). Optional.")]
        [SerializeField] GameObject m_dropOnDefeat; // PF_Pickup_Tape
        [Tooltip("Drawing tinted while hurt or stunned (optional; empty = first SpriteRenderer in the children).")]
        [SerializeField] SpriteRenderer m_sprite; // Feedback
        [SerializeField] Color m_hurtColor = new Color(0.4f, 0.35f, 0.9f); // Ink blue flash
        [SerializeField] Color m_stunColor = new Color(0.5f, 0.58f, 0.95f); // Projector-light blue while hypnotized
        [Tooltip("05/12: Osqui's boned boss. When set, hurt / stun tints go to the whole rig and the death clip plays before the dissolve.")]
        [SerializeField] BossRigAnimator m_rig; // Animated boss (empty = old flat sprite)
        [Tooltip("05/12: attacks, phases, roar and intro of the fight. Empty = fights like a guard with more health.")]
        [SerializeField] BossMoveset m_moveset; // Fight choreography
        [Tooltip("08/12 prototype. On = \"Mancha la copia\" (three acts, the ink blinds it). Off = the old fight with the four projectors.")]
        [SerializeField] bool m_useInkFight = true; // Which fight

        float m_invulnerableUntil; // Time when it can take damage again
        float m_stunnedUntil; // Time when the stun ends
        Color m_baseColor; // Sprite color at rest
        bool m_frozeAgent; // True while the stun holds the agent
        bool m_goingToWatch; // Walking toward a projection
        Vector3 m_watchPoint; // Where it stops to watch
        float m_watchSeconds; // Stun length once it arrives
        float m_watchGiveUpAt; // Time when it stops walking and watches anyway
        BossInkFight m_inkFight; // New fight (null = old one)
        SpriteWallGuard m_wallGuard; // Keeps its head out of the walls
        float m_wallGuardBackAt; // Time when the guard works again
        Vector3 m_wallHeldAt; // Where the wall was holding it
        const float k_wallPatience = 0.3f, k_wallFreeTime = 1.5f, k_wallFreeMeters = 1f; // Seconds held before it lets go, for how long, and how far north at most

        public int Health { get; private set; } // Current health
        public int MaxHealth => m_maxHealth; // Max health (HUD bar)
        public int PhaseIndex { get; private set; } = -1; // Current phase (0-based)
        public string PhaseName => m_inkFight ? m_inkFight.ActName : PhaseIndex >= 0 && PhaseIndex < m_phases.Length ? m_phases[PhaseIndex].Name : ""; // Debug / HUD
        public bool IsStunned => Time.time < m_stunnedUntil; // True while stunned
        public bool IsGoingToWatch => m_goingToWatch; // True while walking to a projection
        public bool IsDefeated => State == EnemyState.Dead; // True once beaten
        public BossInkFight InkFight => m_inkFight; // New fight, or null
        public bool IsOpen => IsStunned || (m_inkFight && m_moveset && m_moveset.IsDizzy); // Any hit counts now
        public bool IsInvulnerable => Time.time < m_invulnerableUntil; // Grace time after a hit
        protected override bool CanErase => !m_inkFight; // New fight: only attacks warned on the floor

        public event Action<int, int> OnHealthChanged; // (current, max) for the HUD bar
        public event Action<int> OnPhaseChanged; // New phase index (music, attacks, dialogue)
        public event Action<float> OnStunned; // Stun seconds (projector memory, sound)
        public event Action OnDefeated; // Last tape and ending (#12)
        public event Action<int> OnReinforcementsCalled; // Guards called (HUD hint, sound)

        public UnityEngine.AI.NavMeshAgent NavAgent => Agent; // For BossMoveset
        public float PhaseChaseSpeed => ChaseSpeed; // Speed of the current phase
        public float PhaseAttackCooldown => AttackCooldown; // Cooldown of the current phase
        public void KeepHunting(Transform target) => KeepChasing(target); // BossMoveset: always knows where Ollie is

        protected override float DissolveDelay => m_rig && m_rig.HasDeathClip ? m_rig.DeathTime + 0.4f : 0f; // Death clip, then the puddle

        // Full health and first phase.
        protected override void Awake()
        {
            base.Awake(); // Enemy setup (senses, agent)
            var fight = GetComponent<BossInkFight>(); // Maybe in the prefab
            if (!fight) fight = gameObject.AddComponent<BossInkFight>(); // Or added here
            if (m_useInkFight) { m_inkFight = fight; m_maxHealth = BossInkFight.Lives; } // As many lives as Ollie
            Health = m_maxHealth; // Full
            if (!m_rig) m_rig = GetComponentInChildren<BossRigAnimator>(true); // Animated boss, if any
            if (!m_moveset) m_moveset = GetComponent<BossMoveset>(); // Fight choreography, if any
            if (!m_sprite) m_sprite = GetComponentInChildren<SpriteRenderer>(); // Default drawing
            if (m_sprite) m_baseColor = m_sprite.color; // Rest color
            m_wallGuard = GetComponent<SpriteWallGuard>(); // Optional
            if (m_inkFight) PhaseIndex = 0; else UpdatePhase(); // Phase 0
        }

        // Stunned: stands still and does not sense; otherwise behaves like any enemy.
        protected override void Update()
        {
            if (IsDefeated) return; // Beaten
            PassWall(); // Never held by a wall
            if (IsStunned) // Projector memory, etc.
            {
                if (Agent && Agent.isOnNavMesh) { Agent.isStopped = true; Agent.velocity = Vector3.zero; m_frozeAgent = true; } // Frozen
                Tint(m_inkFight ? m_baseColor : m_stunColor); // Grey (new fight: its own colours, so the ink stains are seen)
                return; // No sensing, no attacks
            }
            if (m_frozeAgent && Agent && Agent.isOnNavMesh) { Agent.isStopped = false; m_frozeAgent = false; } // Resume once after a stun
            if (m_inkFight) { Tint(IsInvulnerable && Time.timeScale > 0f ? m_hurtColor : m_baseColor); m_inkFight.TickBoss(); return; } // New fight
            if (m_goingToWatch) { WalkToProjection(); return; } // Drawn by the memory: ignores Ollie on the way
            Tint(Time.time < m_invulnerableUntil ? m_hurtColor : m_baseColor); // Flash after a hit
            if (m_moveset && m_moveset.TickFight()) return; // The fight drives it (attacks, roar)
            base.Update(); // Patrol / investigate / chase
        }

        // It is so tall that its head touches the north wall from far away, and the guard held it there for good when it had to walk around a crate (08/12).
        void PassWall()
        {
            if (!m_wallGuard || !Agent || !Agent.isOnNavMesh) return; // Nothing holds it
            bool turning = Agent.hasPath && (Agent.steeringTarget - Agent.destination).sqrMagnitude > 0.25f; // Going around something, not straight to its target
            if (m_wallGuard.enabled) // Working
            {
                if (!turning || m_wallGuard.BlockedTime < k_wallPatience) return; // Free, or it should stay out of the wall
                m_wallGuard.enabled = false; // Lets it through
                m_wallGuardBackAt = Time.time + k_wallFreeTime; // For a moment
                m_wallHeldAt = transform.position; // To measure how far it goes
            }
            else if (Time.time >= m_wallGuardBackAt || transform.position.z - m_wallHeldAt.z > k_wallFreeMeters) m_wallGuard.enabled = true; // Back before it sinks into the wall
        }

        /// <summary>Freezes the boss and opens it to damage for the given seconds (projectors proposal).</summary>
        public void Stun(float seconds)
        {
            if (IsDefeated || seconds <= 0f) return; // Nothing to do
            if (m_moveset) m_moveset.Interrupt(); // Any attack is cut
            m_stunnedUntil = Mathf.Max(m_stunnedUntil, Time.time + seconds); // Extend, never shorten
            OnStunned?.Invoke(seconds); // Listeners
        }

        /// <summary>A memory is playing on a projector: walk to its screen and watch it (stunned) for the given seconds.</summary>
        public void WatchProjection(Vector3 screenPoint, float seconds)
        {
            if (IsDefeated || seconds <= 0f) return; // Nothing to do
            if (m_moveset) m_moveset.Interrupt(); // The memory beats any attack
            m_watchPoint = screenPoint; // Destination
            m_watchSeconds = seconds; // Stun once there
            m_watchGiveUpAt = Time.time + m_watchWalkTimeout; // Safety
            m_goingToWatch = true; // Start walking
            if (Agent && Agent.isOnNavMesh) { Agent.isStopped = false; Agent.speed = ChaseSpeed; Agent.SetDestination(screenPoint); } // Hurry to the screen
            Debug.Log($"[BossReplacement] drawn to a projection at {screenPoint}", this); // Console
        }

        // Walks to the projection; stunned on arrival or when the walk takes too long.
        void WalkToProjection()
        {
            Tint(m_baseColor); // Normal look while walking
            Vector3 d = m_watchPoint - transform.position; d.y = 0f; // Flat offset
            bool arrived = d.sqrMagnitude <= m_watchDistance * m_watchDistance; // In front of the screen
            if (!arrived && Time.time < m_watchGiveUpAt) return; // Still walking
            m_goingToWatch = false; // Done walking
            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d.normalized); // Face the memory
            Stun(m_watchSeconds); // Hypnotized
        }

        /// <summary>Ink drops and corrector hits take one health point instead of erasing it.</summary>
        public override void TakeDamage(DamageInfo info)
        {
            if (IsDefeated) return; // Already beaten
            if (m_inkFight) { m_inkFight.TakeHit(info); return; } // New fight
            if (Time.time < m_invulnerableUntil) return; // Grace time after a hit
            if (m_onlyVulnerableWhenStunned && !IsStunned) return; // Option A: only while a memory is projected
            Health = Mathf.Max(0, Health - Mathf.Max(1, info.Amount)); // At least one point per hit
            m_invulnerableUntil = Time.time + m_hitInvulnerability; // Grace time
            if (m_oneHitPerStun) m_stunnedUntil = 0f; // The hit wakes it up: next memory needed
            OnHealthChanged?.Invoke(Health, m_maxHealth); // HUD bar
            Debug.Log($"[BossReplacement] hit by {info.Type}: {Health}/{m_maxHealth}", this); // Console
            if (Health <= 0) { Defeat(); return; } // Beaten
            UpdatePhase(); // Maybe a new phase
        }

        // ---------- New fight (BossInkFight decides, the boss obeys) ----------

        /// <summary>Guard behaviour for this frame: patrols, hears, sees and chases.</summary>
        public void RunBrain() => base.Update(); // Like any enemy
        // Ollie is hidden if a crate stack covers any part of her, seen from its eyes: with the plain rule (a line to the middle of her body) it saw her past the corners.
        protected override bool IsBehindCover(Transform target)
        {
            if (!m_inkFight) return false; // Old fight: plain rule
            Vector3 eye = transform.position + Vector3.up * 1.5f, body = target.position + Vector3.up * 0.75f; // From, to
            Vector3 side = Vector3.Cross(Vector3.up, body - eye); side.y = 0f; side = side.normalized * 0.7f; // To both sides of her
            return CrateBetween(eye, body) || CrateBetween(eye, body + side) || CrateBetween(eye, body - side); // Any part
        }

        // A crate stack between two points.
        static bool CrateBetween(Vector3 from, Vector3 to)
        {
            foreach (var hit in Physics.RaycastAll(from, (to - from).normalized, (to - from).magnitude, ~0, QueryTriggerInteraction.Ignore))
                if (hit.collider.GetComponentInParent<LastFrame.GameFeel.InkBreakable>()) return true; // Crates
            return false;
        }

        /// <summary>Searches around these points.</summary>
        public void Search(Transform[] points, float speed, float wait) => SetRoute(points, speed, wait); // Route
        /// <summary>Loses Ollie and goes back to searching.</summary>
        public void LoseOllie() => Forget(); // Calm
        /// <summary>Speed while it chases.</summary>
        public void SetChaseSpeed(float speed) => ChaseSpeed = speed; // Per act
        /// <summary>Ends the stun now.</summary>
        public void WakeUp() => m_stunnedUntil = 0f; // Awake
        /// <summary>The last life is gone and the show is over: dissolves and drops the tape.</summary>
        public void Beat() => Defeat(); // Same end as the old fight

        /// <summary>Takes one life (the bar, the hit feedback) without dying.</summary>
        public void LoseLife()
        {
            Health = Mathf.Max(0, Health - 1); // One less
            m_invulnerableUntil = Time.time + m_hitInvulnerability; // Grace time
            m_stunnedUntil = 0f; // Awake
            OnHealthChanged?.Invoke(Health, m_maxHealth); // HUD bar and feedback
            Debug.Log($"[BossReplacement] {Health}/{m_maxHealth} lives left", this); // Console
        }

        /// <summary>Gives one life back (it undoes a hit).</summary>
        public void RestoreLife()
        {
            Health = Mathf.Min(m_maxHealth, Health + 1); // One more
            OnHealthChanged?.Invoke(Health, m_maxHealth); // HUD bar
        }

        /// <summary>Starts an act (bar label, sound).</summary>
        public void SetAct(int index)
        {
            PhaseIndex = index; // Wind-up times and label
            OnPhaseChanged?.Invoke(index); // Listeners
        }

        // Picks the deepest phase whose threshold the health has crossed and applies its values.
        void UpdatePhase()
        {
            if (m_phases == null || m_phases.Length == 0) return; // No phases set
            float fraction = (float)Health / m_maxHealth; // 1 -> 0
            int index = 0; // First phase by default
            for (int i = 0; i < m_phases.Length; i++) if (fraction <= m_phases[i].StartsBelowHealth) index = i; // Deepest crossed threshold
            if (index == PhaseIndex) return; // Same phase
            PhaseIndex = index; // New phase
            ChaseSpeed = m_phases[index].ChaseSpeed; // Faster
            AttackCooldown = m_phases[index].AttackCooldown; // Hits more often
            Debug.Log($"[BossReplacement] phase {index + 1}: {m_phases[index].Name}", this); // Console
            OnPhaseChanged?.Invoke(index); // Listeners
            if (index > 0) CallReinforcements(m_phases[index].Reinforcements); // Escalation (not at the start)
        }

        // Sends the nearest guards to Ollie (same call as the camera alarm).
        void CallReinforcements(int count)
        {
            if (count <= 0) return; // Nothing to call
            var player = FindFirstObjectByType<LastFrame.Player.PlayerMovement>(); // Ollie (she is untagged)
            Vector3 target = player ? player.transform.position : transform.position; // Where they go
            var guards = new System.Collections.Generic.List<EnemyAI>(FindObjectsByType<EnemyAI>(FindObjectsSortMode.None)); // Every enemy
            guards.RemoveAll(g => g == this || g.State == EnemyState.Dead); // Only living guards
            guards.Sort((a, b) => (a.transform.position - target).sqrMagnitude.CompareTo((b.transform.position - target).sqrMagnitude)); // Nearest first
            int called = Mathf.Min(count, guards.Count); // As many as exist
            for (int i = 0; i < called; i++) guards[i].HearAlarm(target); // Go to Ollie
            Debug.Log($"[BossReplacement] called {called} reinforcements", this); // Console
            if (called > 0) OnReinforcementsCalled?.Invoke(called); // Listeners (05/12: none left after the arena door rule, so no call sound)
        }

        // Beaten: drops the last tape and dissolves like any enemy.
        void Defeat()
        {
            if (m_moveset) m_moveset.Interrupt(); // No more attacks
            if (m_dropOnDefeat) Instantiate(m_dropOnDefeat, new Vector3(transform.position.x, 0f, transform.position.z), Quaternion.identity); // Last tape
            OnDefeated?.Invoke(); // Ending (#12)
            Debug.Log("[BossReplacement] defeated", this); // Console
            Erase(); // Same dissolve as the guards
        }

        // Tints the drawing (no-op without a sprite).
        void Tint(Color c)
        {
            if (m_rig) { m_rig.SetTint(c == m_baseColor ? Color.white : c); return; } // Whole rig
            if (m_sprite && m_sprite.color != c) m_sprite.color = c; // Apply only on change
        }
    }
}
