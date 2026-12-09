using System; // Action delegates for events
using LastFrame.Enemies; // BossReplacement
using LastFrame.Player; // PlayerInputReader (E key)
using TMPro; // TextMeshPro prompt
using UnityEngine; // MonoBehaviour, AudioSource

namespace LastFrame.Level // Level pieces of Last Frame
{
    /// <summary>
    /// A film projector in set 5 (boss fight, option A, issue #11). Ollie presses E to play one of her memories:
    /// El Reemplazo walks to the screen, stands hypnotized for a few seconds and can take one hit (BossReplacement).
    /// 05/12: a projector is spent only when the boss takes a hit during its memory. A missed memory recharges after
    /// m_rechargeSeconds (or at once with Recharge(), e.g. an ink button), so the fight can always be finished.
    /// </summary>
    public class BossProjector : MonoBehaviour // Memory projector
    {
        [Header("Use")]
        [SerializeField] float m_radius = 1.8f; // Distance on the floor to use it (meters)
        [SerializeField] float m_stunSeconds = 4f; // How long the boss watches the memory
        [Tooltip("On = needs one collected tape per projector used in this run (SetFlow.TapesCollected). Off = free (tests).")]
        [SerializeField] bool m_requiresCollectedTape = false; // Narrative option, pending team decision
        [SerializeField] string m_readyPrompt = "E · Proyectar recuerdo"; // Ready
        [SerializeField] string m_noTapePrompt = "Necesitas una cinta"; // No tape left
        [SerializeField] string m_usedPrompt = ""; // Already played (empty = no prompt)
        [Tooltip("05/12: seconds before a missed memory can be played again.")]
        [SerializeField] float m_rechargeSeconds = 5f; // Retry time after a miss
        [SerializeField] string m_rechargingPrompt = "Rebobinando…"; // While it recharges

        [Header("Links")]
        [Tooltip("Empty = the first boss in the scene.")]
        [SerializeField] BossReplacement m_boss; // Who watches
        [Tooltip("Where the memory is shown (the boss walks here). Empty = child Screen, or 3 m in front.")]
        [SerializeField] Transform m_screen; // Projection point

        [Header("Look (placeholder)")]
        [Header("Projector Sprites")]
        [SerializeField] Sprite m_readySprite;
        [SerializeField] Sprite m_activeSprite;
        [SerializeField] Sprite m_usedSprite;
        [SerializeField] SpriteRenderer m_body; // Empty = child Visual/Sprite
        [SerializeField] SpriteRenderer m_outline; // Empty = child Visual/Outline
        [SerializeField] TextMeshPro m_prompt; // Empty = child Visual/Prompt
        [SerializeField] SpriteRenderer m_screenLight; // Empty = child Screen/Light (shown while playing)
        [SerializeField] Color m_readyColor = new Color(0.95f, 0.78f, 0.35f); // Warm, usable
        [SerializeField] Color m_usedColor = new Color(0.3f, 0.28f, 0.3f); // Grey, spent
        [SerializeField] float m_glowSpeed = 4f; // Outline pulse speed
        [SerializeField] float m_promptSize = 4.4f; // Size of the prompt letters (the key is bigger)

        [Header("Sound")]
        [SerializeField] AudioClip m_playSound; // Projector rattle
        [SerializeField, Range(0f, 1f)] float m_volume = 1f; // Volume

        static PlayerInputReader s_player; // Ollie (cached)
        static int s_used; // Projectors used in this scene (for the tape rule)
        float m_lightUntil; // Time when the screen light goes off
        static BossProjector s_lastPlayed; // Gets the credit when the boss is hit
        bool m_waiting; // Its memory is playing and no hit landed yet
        float m_readyAt; // Time when a missed memory can be played again
        float m_playedAt; // Time of the last projection
        bool m_promptStyled; // The prompt already has its look

        /// <summary>True once its memory has been played.</summary>
        public bool Used { get; private set; } // Single use
        /// <summary>A memory starts playing on this projector.</summary>
        public event Action<BossProjector> OnProjected; // Music, dialogue, HUD

        // ---------- New fight (BossInkFight): the projectors are the prize, not the way to hurt it ----------

        /// <summary>The new fight drives the projectors.</summary>
        public static bool Scripted { get; set; } // Off = old rules
        bool m_lit; // Showing its memory for good
        string m_question; // Prompt while it waits for Ollie (null = nothing to do)
        Action m_answer; // What E does

        /// <summary>Where its memory is seen.</summary>
        public Vector3 ScreenPoint => m_screen ? m_screen.position : transform.position;

        /// <summary>The picture of its memory.</summary>
        public SpriteRenderer Picture => m_screenLight;
        /// <summary>Shows or hides its memory without a sound.</summary>
        public void ShowMemory(bool on) { m_lit = on; }

        /// <summary>Turns it on and leaves its memory on screen.</summary>
        public void TurnOn()
        {
            if (m_lit) return; // Already on
            m_lit = true; // For good
            OnProjected?.Invoke(this); // Rattle
        }

        /// <summary>Waits for Ollie to press E here (the end of the fight).</summary>
        public void Ask(string prompt, Action answer) { m_question = prompt; m_answer = answer; }

        // Its look and the last question.
        void UpdateScripted()
        {
            if (m_body && m_activeSprite && m_readySprite) { m_body.sprite = m_lit ? m_activeSprite : m_readySprite; m_body.color = Color.white; } // On or off
            if (m_screenLight) m_screenLight.enabled = m_lit; // Memory
            PlayerInputReader player = FindPlayer(); // Ollie
            bool near = m_answer != null && player && IsNear(player.transform.position) && !Core.GameplayLock.IsLocked; // Something to do here
            ShowNear(near); // Prompt
            if (!near) return; // Far
            if (m_prompt) m_prompt.text = LastFrame.GameFeel.KeyIcons.Prompt(m_question); // E
            if (!player.InteractPressedThisFrame) return; // Waiting
            var answer = m_answer; m_answer = null; // Only once
            ShowNear(false); // Done
            answer(); // Go
        }

        // True when Ollie may play a memory here.
        public bool CanUse => !Used && !m_waiting && !Recharging && !(s_lastPlayed && s_lastPlayed.m_waiting) && (!m_requiresCollectedTape || s_used < Core.SetFlow.TapesCollected); // Tape rule
        /// <summary>True while a missed memory rewinds.</summary>
        public bool Recharging => Time.time < m_readyAt; // Retry timer

        // Resets the per-scene counter when a scene starts.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_used = 0; s_player = null; s_lastPlayed = null; s_missTipShown = false; Scripted = false; } // Domain reload off safe

        // Finds the optional children and hides the prompt and outline.
        void Awake()
        {
            s_used = 0; s_missTipShown = false; // New scene, new fight
            Transform visual = transform.Find("Visual"); // Placeholder root
            if (!m_body && visual) { var t = visual.Find("Sprite"); if (t) m_body = t.GetComponent<SpriteRenderer>(); } // Default body
            if (!m_outline && visual) { var t = visual.Find("Outline"); if (t) m_outline = t.GetComponent<SpriteRenderer>(); } // Default outline
            if (!m_prompt && visual) { var t = visual.Find("Prompt"); if (t) m_prompt = t.GetComponent<TextMeshPro>(); } // Default prompt
            if (!m_screen) m_screen = transform.Find("Screen"); // Default screen
            if (!m_screenLight && m_screen) { var t = m_screen.Find("Light"); if (t) m_screenLight = t.GetComponent<SpriteRenderer>(); } // Default light
            if (m_screenLight) m_screenLight.enabled = false; // Dark until played
            ShowNear(false); // Hidden until Ollie comes
        }

        // Once the camera exists.
        void Start()
        {
            FaceScreen(); // Lens toward its memory
        }

        // 08/12: the key and its text were too small and pale to read in the middle of the fight. Done the first time it shows.
        void StylePrompt()
        {
            m_promptStyled = true; // Once
            m_prompt.fontSize = m_promptSize; // Bigger
            m_prompt.fontStyle = FontStyles.Normal; // The font is already bold: twice bold ate the outline
            m_prompt.textWrappingMode = TextWrappingModes.NoWrap; // One line
            m_prompt.sortingOrder = 60; // Over every drawing
            m_prompt.color = new Color(1f, 0.97f, 0.86f); // Lighter cream
            LastFrame.GameFeel.UIJuice.Outline(m_prompt, 0.45f, new Color32(26, 20, 34, 255)); // Dark ink, thick enough to see from the gameplay camera
            m_prompt.fontMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, 0.3f); // The outline grows inward: thicker letters make up for it
            m_prompt.UpdateMeshPadding(); // Room for the outline
        }

        // 08/12: the projector always lit to the right, even with its memory on the left.
        void FaceScreen()
        {
            var cam = Camera.main; // Left and right as seen on screen
            if (m_body && m_screen && cam) m_body.flipX = Vector3.Dot(m_screen.position - transform.position, cam.transform.right) < 0f; // Drawn looking to the right
        }

        void OnDestroy() { if (m_boss) m_boss.OnHealthChanged -= BossHit; } // Clean listener

        // The boss lost health: the latest memory did its job and that projector is spent.
        void BossHit(int health, int max)
        {
            if (!m_waiting || s_lastPlayed != this) return; // Not this memory
            m_waiting = false; Used = true; s_used++; // Spent for good
            m_lightUntil = Mathf.Min(m_lightUntil, Time.time + 0.6f); // Light off soon
        }

        // A playing memory that ended without a hit starts rewinding.
        void TickWaiting()
        {
            if (!m_waiting) return; // Nothing pending
            bool watching = m_boss && !m_boss.IsDefeated && (m_boss.IsGoingToWatch || m_boss.IsStunned); // Memory still working
            if (watching || Time.time < m_playedAt + 0.5f) return; // Give it time to start
            m_waiting = false; // Missed
            m_lightUntil = 0f; // Dark
            if (m_boss && m_boss.IsDefeated) return; // Fight over
            m_readyAt = Time.time + m_rechargeSeconds; // Rewind
            if (!s_missTipShown) { s_missTipShown = true; LastFrame.GameFeel.ScreenToast.Show("El proyector se rebobina: espera o dispárale <wave>tinta</wave> al botón REBOBINAR", new Color(0.55f, 0.8f, 1f), 3.2f); }
        }
        static bool s_missTipShown; // First miss explains the rewind

        /// <summary>Makes a missed projector ready at once (ink buttons, tests). Spent projectors stay spent.</summary>
        public void Recharge() { if (!Used && !m_waiting) m_readyAt = 0f; }

        /// <summary>Recharges every projector of the scene (wired to the arena ink button).</summary>
        public void RechargeAll() { foreach (var p in FindObjectsByType<BossProjector>()) p.Recharge(); }

        // Shows the state and listens for E while Ollie is close.
        void Update()
        {
            if (Scripted) { UpdateScripted(); return; } // New fight
            TickWaiting(); // Missed memories rewind
            bool isProjecting = Time.time < m_lightUntil;

            if (m_body)
            {
                Sprite stateSprite = isProjecting
                    ? m_activeSprite
                    : (Used || Recharging ? m_usedSprite : m_readySprite);

                if (stateSprite != null)
                {
                    m_body.sprite = stateSprite;
                    m_body.color = Color.white;
                }
                else
                {
                    m_body.color = Used || Recharging ? m_usedColor : m_readyColor;
                }
            }

            if (m_screenLight)
                m_screenLight.enabled = isProjecting;

            PlayerInputReader player = FindPlayer(); // Ollie
            bool near = player && IsNear(player.transform.position); // In range?
            string text = Used ? m_usedPrompt : m_waiting ? "" : Recharging ? m_rechargingPrompt + " " + Mathf.CeilToInt(m_readyAt - Time.time) : (CanUse ? LastFrame.GameFeel.KeyIcons.Prompt(m_readyPrompt) : m_noTapePrompt); // What to say
            ShowNear(near && !string.IsNullOrEmpty(text)); // Outline and prompt
            if (!near) return; // Nothing else to do
            if (m_prompt) m_prompt.text = text; // Prompt
            if (m_outline) { Color c = m_outline.color; c.a = Mathf.Lerp(0.35f, 1f, (Mathf.Sin(Time.time * m_glowSpeed) + 1f) * 0.5f); m_outline.color = c; } // Glow
            if (player.InteractPressedThisFrame) TryProject(); // E
        }

        /// <summary>Plays the memory without the E key (tests, scripted events). Returns false if it cannot be used.</summary>
        public bool TryProject()
        {
            if (!CanUse) return false; // Spent or no tape
            if (!m_boss) m_boss = FindFirstObjectByType<BossReplacement>(); // Default boss
            if (m_boss) { m_boss.OnHealthChanged -= BossHit; m_boss.OnHealthChanged += BossHit; } // Spent only on a hit
            m_waiting = true; // Memory playing
            m_playedAt = Time.time; // For the miss check
            s_lastPlayed = this; // This one gets the hit
            m_lightUntil = Time.time + m_stunSeconds + 3f; // Light while the boss walks and watches
            Vector3 point = m_screen ? m_screen.position : transform.position + transform.forward * 3f; // Projection point
            if (m_boss && !m_boss.IsDefeated) m_boss.WatchProjection(point, m_stunSeconds); // The boss comes to watch
            if (m_playSound) AudioSource.PlayClipAtPoint(m_playSound, transform.position, m_volume); // Rattle
            OnProjected?.Invoke(this); // Listeners
            return true; // Played
        }

        // Shows or hides the outline and the prompt.
        void ShowNear(bool near)
        {
            if (m_outline) m_outline.enabled = near; // Outline when close
            if (m_prompt) m_prompt.gameObject.SetActive(near); // Prompt only when close
            if (m_prompt && near && !m_promptStyled) StylePrompt(); // First time
        }

        // True when Ollie is within the radius on the floor and roughly at the same height.
        bool IsNear(Vector3 playerPos)
        {
            Vector3 d = playerPos - transform.position; // Offset
            if (Mathf.Abs(d.y) > 2f) return false; // Different floor
            d.y = 0f; // Flat distance
            return d.sqrMagnitude <= m_radius * m_radius; // Inside the radius
        }

        // Finds Ollie once and keeps the reference.
        static PlayerInputReader FindPlayer()
        {
            if (!s_player) s_player = FindFirstObjectByType<PlayerInputReader>(); // Unity null check
            return s_player; // Ollie or null
        }

        // Shows the use radius and the screen point in the Scene view.
        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.95f, 0.78f, 0.35f, 0.8f); // Warm
            Gizmos.DrawWireSphere(transform.position, m_radius); // Radius
            Vector3 point = m_screen ? m_screen.position : transform.position + transform.forward * 3f; // Screen
            Gizmos.DrawLine(transform.position, point); // Beam
            Gizmos.DrawWireCube(point, new Vector3(1.5f, 1f, 0.1f)); // Screen
        }
    }
}
