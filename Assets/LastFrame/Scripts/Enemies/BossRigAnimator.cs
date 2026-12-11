using UnityEngine; // MonoBehaviour, Animator, SpriteRenderer
using UnityEngine.AI; // NavMeshAgent (real velocity)

namespace LastFrame.Enemies // Enemy scripts of Last Frame
{
    /// <summary>
    /// 05/12: drives Osqui's boned boss (BossCompo.psb, controller "BossCompo 2") from BossReplacement.
    /// The controller has five states and no transitions, so this script picks the clip: walks while the agent moves
    /// (still = walk pose held), swings the spear on each eraser hit, plays the poses the fight asks for (call, stunned)
    /// and plays the death once when it is beaten. It also flips left/right on screen
    /// (the rig is side view only) and tints every part together (hurt / stunned colours come from BossReplacement).
    /// Put it on the rig root (the object with the Animator), under the enemy's billboard Visual2D.
    /// </summary>
    [RequireComponent(typeof(Animator))] // Plays the boss clips
    public class BossRigAnimator : MonoBehaviour // Boss boned animation driver
    {
        [Header("States (BossCompo 2)")] // Names in the controller
        [SerializeField] string m_walk = "Boss_walk";
        [SerializeField] string m_attack = "Boss_Attack";
        [SerializeField] string m_call = "Boss_call";
        [SerializeField] string m_stunned = "Boss_stunned";
        [SerializeField] string m_death = "Boss_death";

        [Header("Timing")] // Seconds each one-shot blocks walk
        [SerializeField] float m_attackTime = 0.8f; // Spear swing
        [SerializeField] float m_deathTime = 1f; // Death clip, then it holds the last pose

        [Header("Feel")]
        [Tooltip("True when the drawing looks to the right at scale x = +1.")]
        [SerializeField] bool m_drawnFacingRight = true;
        [SerializeField] float m_moveThreshold = 0.2f; // m/s that count as walking
        [SerializeField] float m_chaseAnimSpeed = 1.4f; // Walk clip speed while chasing
        [SerializeField] Color m_chaseTint = new Color(1f, 0.82f, 0.82f); // Slight red while hunting
        [SerializeField] Color m_deadTint = new Color(0.15f, 0.15f, 0.45f); // Ink blue when beaten

        [Header("Fit (posed rig)")] // The animated pose is smaller and lower than the flat PSB, so it is measured once animated
        [SerializeField] bool m_autoFit = true; // Measure after the first posed frames and fit
        [Tooltip("Height of the posed drawing in the parent's local units (Visual2D). The old capybara was 2.1.")]
        [SerializeField] float m_fitHeight = 2.4f;
        [Tooltip("Local Y of the feet (0 = on the floor).")]
        [SerializeField] float m_feetY = 0f;

        Animator m_animator; // Rig clips
        int m_fitFrames = 3; // Frames to wait for the skinning before measuring
        BossReplacement m_boss; // State and events
        NavMeshAgent m_agent; // Direction of travel
        SpriteRenderer[] m_parts; // Head, arms, spear... (tinted together)
        Color[] m_baseColors; // Original part colours
        Vector3 m_baseScale; // Rig scale (x sign flips it)
        Vector3 m_basePosition; // Rig offset (mirrored with it)
        bool m_left; // Facing left on screen
        string m_current; // State playing now
        float m_oneShotEnd; // When the attack / call ends
        float m_deathAt = -1f; // When the death clip started
        Color m_extraTint = Color.white; // Hurt / stunned tint from the boss
        float m_fade = 1f; // 1 = solid, 0 = gone (it comes undone at the end)
        Color m_flash = Color.white; // Wind-up warning flash from BossMoveset (white = none)
        float m_oneShotSpeed = 1f; // Clip speed while a scripted move plays (0 = hold the pose)
        float m_scriptedEnd; // When a BossMoveset move stops driving the rig
        bool m_scriptedFacing; // Facing set by the moveset during the move

        public string AttackState => m_attack;
        public string CallState => m_call;
        public string StunnedState => m_stunned;
        public string WalkState => m_walk;
        public string DeathState => m_death;

        /// <summary>05/12: true once the auto-fit (height, feet on the floor) has run. BossEntrance waits for it before hiding the boss.</summary>
        public bool IsFitted => !m_autoFit || m_fitFrames < 0;

        public bool HasDeathClip => !string.IsNullOrEmpty(m_death); // The boss waits for it before dissolving
        public float DeathTime => m_deathTime;

        void Awake()
        {
            m_animator = GetComponent<Animator>();
            m_animator.applyRootMotion = false; // The NavMesh agent moves the boss
            m_boss = GetComponentInParent<BossReplacement>();
            m_agent = GetComponentInParent<NavMeshAgent>();
            m_parts = GetComponentsInChildren<SpriteRenderer>(true);
            m_baseColors = new Color[m_parts.Length];
            for (int i = 0; i < m_parts.Length; i++) m_baseColors[i] = m_parts[i].color;
            m_baseScale = transform.localScale; m_baseScale.x = Mathf.Abs(m_baseScale.x);
            m_basePosition = transform.localPosition;
            m_left = !m_drawnFacingRight;
        }

        void OnEnable()
        {
            if (!m_boss) return;
            m_boss.OnAttack += HandleAttack;
        }

        void OnDisable()
        {
            if (!m_boss) return;
            m_boss.OnAttack -= HandleAttack;
        }

        void HandleAttack(GameObject target)
        {
            if (Time.time < m_scriptedEnd) return; // The moveset already plays its own swing
            m_oneShotEnd = Time.time + m_attackTime; Play(m_attack, true);
            if (target) FaceTowards(target.transform.position - transform.position); // Spear toward her
        }


        /// <summary>Hurt / stunned colour from BossReplacement (white = none).</summary>
        public void SetTint(Color tint) { m_extraTint = tint; }

        /// <summary>How solid the drawing is (1 = normal, 0 = gone). Kept after it is beaten.</summary>
        public void SetFade(float alpha) { m_fade = Mathf.Clamp01(alpha); ApplyTint(m_boss && m_boss.State == EnemyState.Dead ? m_deadTint : Color.white, true); }

        /// <summary>Wind-up warning flash from the moveset (white = none). Multiplied with the other tints.</summary>
        public void SetFlash(Color flash) { m_flash = flash; }

        /// <summary>BossMoveset: plays a state for some seconds at a clip speed (0 = hold the pose at startAt).</summary>
        public void Perform(string state, float seconds, float speed = 1f, float startAt = 0f)
        {
            if (string.IsNullOrEmpty(state)) return;
            m_scriptedEnd = Time.time + seconds; m_oneShotEnd = Mathf.Max(m_oneShotEnd, m_scriptedEnd);
            m_oneShotSpeed = speed; m_current = state;
            m_animator.Play(state, 0, startAt); m_animator.speed = speed;
        }

        /// <summary>BossMoveset: changes the clip speed of the move playing now (e.g. release a held wind-up pose).</summary>
        public void SetMoveSpeed(float speed) { m_oneShotSpeed = speed; m_animator.speed = speed; }

        /// <summary>BossMoveset: ends any scripted move now (cancelled by a projector, a stun...).</summary>
        public void StopPerforming() { m_scriptedEnd = 0f; m_oneShotEnd = 0f; m_oneShotSpeed = 1f; m_flash = Color.white; m_scriptedFacing = false; }

        // Flushes the Animator back to the upright walk pose so cloned copies never inherit bent bones from Boss_call or Boss_stunned.
        public void ResetToWalk()
        {
            StopPerforming(); // End any scripted pose
            if (!m_animator || string.IsNullOrEmpty(m_walk)) return; // Not ready
            m_current = m_walk; // Track active clip
            m_animator.Play(m_walk, 0, 0f); // Switch to walk
            m_animator.Update(0f); // Apply immediately so WriteDefaults resets spine and neck bones
        }

        /// <summary>BossMoveset: looks left or right toward a world direction during a move.</summary>
        public void Face(Vector3 worldDirection) { FaceTowards(worldDirection); m_scriptedFacing = true; }

        /// <summary>Plays with unscaled time (the boss intro runs while the level is paused).</summary>
        public void UseUnscaledTime(bool on) { m_animator.updateMode = on ? AnimatorUpdateMode.UnscaledTime : AnimatorUpdateMode.Normal; }

        void Update()
        {
            if (!m_boss) return;
            if (m_boss.State == EnemyState.Dead) { UpdateDeath(); return; }

            Vector3 velocity = m_agent ? m_agent.velocity : Vector3.zero; velocity.y = 0f;
            bool moving = velocity.magnitude > m_moveThreshold;
            bool busy = Time.time < m_oneShotEnd; // Attack or call playing
            bool scripted = Time.time < m_scriptedEnd; // BossMoveset drives the clip
            if (!scripted) m_scriptedFacing = false;

            if (m_boss.IsStunned && !scripted) { Play(m_stunned); m_animator.speed = 1f; }
            else if (scripted) m_animator.speed = m_oneShotSpeed;
            else if (!busy)
            {
                Play(m_walk);
                m_animator.speed = moving ? (m_boss.State == EnemyState.Chase ? m_chaseAnimSpeed : 1f) : 0f; // Still: hold the pose
            }
            else m_animator.speed = 1f;

            if (!busy && !m_boss.IsStunned && !m_scriptedFacing) FaceTowards(moving ? velocity : m_boss.transform.forward);
            ApplyFlip();
            ApplyTint((m_boss.State == EnemyState.Chase ? m_chaseTint : Color.white) * m_flash);
        }

        // Death plays once, then holds the last frame.
        void UpdateDeath()
        {
            if (m_deathAt < 0f) { m_deathAt = Time.time; m_animator.speed = 1f; Play(m_death, true); ApplyTint(m_deadTint, true); }
            else if (Time.time - m_deathAt >= m_deathTime) m_animator.speed = 0f;
        }

        // Once the bones are posed: scale to the wanted height, feet on the floor, centred on the enemy.
        void LateUpdate()
        {
            if (!m_autoFit || m_fitFrames < 0) return;
            if (m_fitFrames-- > 0) return;
            var parent = transform.parent; if (!parent || m_parts.Length == 0) return;
            float minY = float.MaxValue, maxY = float.MinValue, minX = float.MaxValue, maxX = float.MinValue;
            foreach (var part in m_parts)
            {
                if (!part || !part.enabled) continue;
                if (IsProp(part.name)) continue; // The spear sticks out: measure and centre the body only
                var b = part.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 local = parent.InverseTransformPoint(corner);
                    minY = Mathf.Min(minY, local.y); maxY = Mathf.Max(maxY, local.y); minX = Mathf.Min(minX, local.x); maxX = Mathf.Max(maxX, local.x);
                }
            }
            float height = maxY - minY; if (height < 0.01f) return;
            float f = m_fitHeight / height;
            Vector3 pos = transform.localPosition; // Current (possibly mirrored) offset
            float sign = Mathf.Sign(transform.localScale.x);
            Vector3 newPos = new Vector3(-f * ((minX + maxX) * 0.5f - pos.x), m_feetY - f * (minY - pos.y), pos.z);
            m_baseScale *= f; m_basePosition = new Vector3(newPos.x * sign, newPos.y, newPos.z); // Stored unmirrored
            ApplyFlip();
        }

        // Held props that should not move the body's centre (the spear and the hand holding it).
        static bool IsProp(string partName)
        {
            string n = partName.ToLowerInvariant();
            return n.Contains("lanza");
        }

        void ApplyFlip()
        {
            float sign = m_left == m_drawnFacingRight ? -1f : 1f;
            Vector3 scale = m_baseScale; scale.x *= sign; transform.localScale = scale;
            Vector3 position = m_basePosition; position.x *= sign; transform.localPosition = position;
        }

        // Left or right on screen from a world direction (straight up/down keeps the last side).
        void FaceTowards(Vector3 direction)
        {
            var cam = Camera.main; if (!cam) return;
            Vector3 right = cam.transform.right; right.y = 0f; direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f || right.sqrMagnitude < 0.0001f) return;
            float side = Vector3.Dot(direction.normalized, right.normalized);
            if (Mathf.Abs(side) > 0.15f) m_left = side < 0f;
        }

        void Play(string state, bool restart = false)
        {
            if (string.IsNullOrEmpty(state) || (state == m_current && !restart)) return;
            m_current = state;
            m_animator.Play(state, 0, 0f);
        }

        // Tints every part: state tint times the boss's hurt / stunned tint.
        void ApplyTint(Color stateTint, bool ignoreExtra = false)
        {
            Color tint = ignoreExtra ? stateTint : stateTint * m_extraTint;
            for (int i = 0; i < m_parts.Length; i++)
                if (m_parts[i]) { Color c = m_baseColors[i] * tint; c.a = m_baseColors[i].a * m_fade; if (m_parts[i].color != c) m_parts[i].color = c; }
        }
    }
}
