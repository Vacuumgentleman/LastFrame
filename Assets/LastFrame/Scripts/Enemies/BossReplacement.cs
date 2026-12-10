using System; // Action delegates for events
using LastFrame.Core; // DamageInfo
using UnityEngine; // MonoBehaviour, SpriteRenderer

namespace LastFrame.Enemies // Enemy scripts of Last Frame
{
    /// <summary>
    /// El Reemplazo, the boss of set 5 (issues #11 and #12). GDD: derives from EnemyAI, with lives instead of one hit,
    /// and a health bar in the HUD. It patrols, hears, smells and chases like any enemy (Liskov), but a hit does not erase it.
    /// Team choice (09/12): the fight is "Mancha la copia" (BossInkFight): it decides each act and the boss obeys.
    /// </summary>
    public class BossReplacement : EnemyAI // The Replacement
    {
        [Header("Boss")] // Inspector group title
        [Tooltip("Seconds without taking damage after a hit (so one burst does not empty the bar).")]
        [SerializeField] float m_hitInvulnerability = 0.8f; // Grace time
        [Tooltip("Spawned where it is defeated (GDD: the last tape, the first frame of her new show). Optional.")]
        [SerializeField] GameObject m_dropOnDefeat; // PF_Pickup_Tape
        [Tooltip("Drawing tinted while hurt or stunned (optional; empty = first SpriteRenderer in the children).")]
        [SerializeField] SpriteRenderer m_sprite; // Feedback
        [SerializeField] Color m_hurtColor = new Color(0.4f, 0.35f, 0.9f); // Ink blue flash
        [Tooltip("05/12: Osqui's boned boss. When set, hurt / stun tints go to the whole rig and the death clip plays before the dissolve.")]
        [SerializeField] BossRigAnimator m_rig; // Animated boss (empty = old flat sprite)
        [Tooltip("05/12: attacks of the fight (sweep, throw, charge). Empty = the one on this object.")]
        [SerializeField] BossMoveset m_moveset; // Fight choreography

        float m_invulnerableUntil; // Time when it can take damage again
        float m_stunnedUntil; // Time when the stun ends
        Color m_baseColor; // Sprite color at rest
        bool m_frozeAgent; // True while the stun holds the agent
        BossInkFight m_inkFight; // The fight
        SpriteWallGuard m_headGuard; // Keeps its head out of the walls
        float m_wallGuardBackAt; // Time when the guard works again
        Vector3 m_wallHeldAt; // Where the wall was holding it
        const float k_wallPatience = 0.3f, k_wallFreeTime = 1.5f, k_wallFreeMeters = 1f; // Seconds held before it lets go, for how long, and how far north at most

        public int Health { get; private set; } // Current health
        public int MaxHealth => BossInkFight.Lives; // Max health (HUD bar)
        public int PhaseIndex { get; private set; } = -1; // Current act (0-based)
        public string PhaseName => m_inkFight ? m_inkFight.ActName : ""; // Debug / HUD
        public bool IsStunned => Time.time < m_stunnedUntil; // True while stunned
        public bool IsDefeated => State == EnemyState.Dead; // True once beaten
        public BossInkFight InkFight => m_inkFight; // The fight
        public bool IsOpen => IsStunned || (m_moveset && m_moveset.IsDizzy); // Any hit counts now
        public bool IsInvulnerable => Time.time < m_invulnerableUntil; // Grace time after a hit
        protected override bool CanErase => false; // Only attacks warned on the floor
        protected override bool UsesEraseEffects => false; // 10/12: its own death (pose, then pixels)

        public event Action<int, int> OnHealthChanged; // (current, max) for the HUD bar
        public event Action<int> OnPhaseChanged; // New act index (bar label, sound)
        public event Action<float> OnStunned; // Stun seconds (blinded by ink, sound)
        public event Action OnDefeated; // Last tape and ending (#12)

        public UnityEngine.AI.NavMeshAgent NavAgent => Agent; // For BossMoveset
        public float PhaseAttackCooldown => AttackCooldown; // Time between attacks
        public void KeepHunting(Transform target) => KeepChasing(target); // BossMoveset: always knows where Ollie is

        protected override float DissolveDelay => m_rig && m_rig.HasDeathClip ? m_rig.DeathTime + 0.4f : 0f; // Death clip, then the puddle

        // Full health and first act.
        protected override void Awake()
        {
            base.Awake(); // Enemy setup (senses, agent)
            m_inkFight = GetComponent<BossInkFight>(); // Maybe in the prefab
            if (!m_inkFight) m_inkFight = gameObject.AddComponent<BossInkFight>(); // Or added here
            Health = MaxHealth; // Full: as many lives as Ollie
            if (!m_rig) m_rig = GetComponentInChildren<BossRigAnimator>(true); // Animated boss, if any
            if (!m_moveset) m_moveset = GetComponent<BossMoveset>(); // Fight choreography, if any
            if (!m_sprite) m_sprite = GetComponentInChildren<SpriteRenderer>(); // Default drawing
            if (m_sprite) m_baseColor = m_sprite.color; // Rest color
            m_headGuard = GetComponent<SpriteWallGuard>(); // Optional
            PhaseIndex = 0; // Act 1
        }

        // Stunned: stands still and does not sense; otherwise the fight drives it.
        protected override void Update()
        {
            if (IsDefeated) return; // Beaten
            PassWall(); // Never held by a wall
            if (IsStunned) // Blinded by ink
            {
                if (Agent && Agent.isOnNavMesh) { Agent.isStopped = true; Agent.velocity = Vector3.zero; m_frozeAgent = true; } // Frozen
                Tint(m_baseColor); // Its own colours, so the ink stains are seen
                return; // No sensing, no attacks
            }
            if (m_frozeAgent && Agent && Agent.isOnNavMesh) { Agent.isStopped = false; m_frozeAgent = false; } // Resume once after a stun
            Tint(IsInvulnerable && Time.timeScale > 0f ? m_hurtColor : m_baseColor); // Flash after a hit
            m_inkFight.TickBoss(); // The fight decides
        }

        // It is so tall that its head touches the north wall from far away, and the guard held it there for good when it had to walk around a crate (08/12).
        void PassWall()
        {
            if (!m_headGuard || !Agent || !Agent.isOnNavMesh) return; // Nothing holds it
            bool turning = Agent.hasPath && (Agent.steeringTarget - Agent.destination).sqrMagnitude > 0.25f; // Going around something, not straight to its target
            if (m_headGuard.enabled) // Working
            {
                if (!turning || m_headGuard.BlockedTime < k_wallPatience) return; // Free, or it should stay out of the wall
                m_headGuard.enabled = false; // Lets it through
                m_wallGuardBackAt = Time.time + k_wallFreeTime; // For a moment
                m_wallHeldAt = transform.position; // To measure how far it goes
            }
            else if (Time.time >= m_wallGuardBackAt || transform.position.z - m_wallHeldAt.z > k_wallFreeMeters) m_headGuard.enabled = true; // Back before it sinks into the wall
        }

        /// <summary>Freezes the boss and opens it to damage for the given seconds (blinded by ink).</summary>
        public void Stun(float seconds)
        {
            if (IsDefeated || seconds <= 0f) return; // Nothing to do
            if (m_moveset) m_moveset.Interrupt(); // Any attack is cut
            m_stunnedUntil = Mathf.Max(m_stunnedUntil, Time.time + seconds); // Extend, never shorten
            OnStunned?.Invoke(seconds); // Listeners
        }

        /// <summary>Ink drops and corrector hits go to the fight, which decides if they take a life.</summary>
        public override void TakeDamage(DamageInfo info)
        {
            if (IsDefeated) return; // Already beaten
            m_inkFight.TakeHit(info); // Its rules
        }

        // ---------- BossInkFight decides, the boss obeys ----------

        /// <summary>Guard behaviour for this frame: patrols, hears, sees and chases.</summary>
        public void RunBrain() => base.Update(); // Like any enemy
        // Ollie is hidden if a crate stack covers any part of her, seen from its eyes: with the plain rule (a line to the middle of her body) it saw her past the corners.
        protected override bool IsBehindCover(Transform target)
        {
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
        public void Beat() => Defeat(); // Tape and dissolve

        /// <summary>Takes one life (the bar, the hit feedback) without dying.</summary>
        public void LoseLife()
        {
            Health = Mathf.Max(0, Health - 1); // One less
            m_invulnerableUntil = Time.time + m_hitInvulnerability; // Grace time
            m_stunnedUntil = 0f; // Awake
            OnHealthChanged?.Invoke(Health, MaxHealth); // HUD bar and feedback
            Debug.Log($"[BossReplacement] {Health}/{MaxHealth} lives left", this); // Console
        }

        /// <summary>Gives one life back (it undoes a hit).</summary>
        public void RestoreLife()
        {
            Health = Mathf.Min(MaxHealth, Health + 1); // One more
            OnHealthChanged?.Invoke(Health, MaxHealth); // HUD bar
        }

        /// <summary>Starts an act (bar label, sound).</summary>
        public void SetAct(int index)
        {
            PhaseIndex = index; // Wind-up times and label
            OnPhaseChanged?.Invoke(index); // Listeners
        }

        // Beaten: drops the last tape and dissolves like any enemy.
        void Defeat()
        {
            if (m_moveset) m_moveset.Interrupt(); // No more attacks
            if (m_dropOnDefeat) Instantiate(m_dropOnDefeat, new Vector3(transform.position.x, 0f, transform.position.z), Quaternion.identity); // Last tape
            OnDefeated?.Invoke(); // Ending (#12)
            Debug.Log("[BossReplacement] defeated", this); // Console
            Erase(false); // Same dissolve as the guards (10/12: not an "enemy erased" in the set results)
        }

        // Tints the drawing (no-op without a sprite).
        void Tint(Color c)
        {
            if (m_rig) { m_rig.SetTint(c == m_baseColor ? Color.white : c); return; } // Whole rig
            if (m_sprite && m_sprite.color != c) m_sprite.color = c; // Apply only on change
        }
    }
}
