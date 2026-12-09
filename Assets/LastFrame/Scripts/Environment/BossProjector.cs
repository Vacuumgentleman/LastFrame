using System; // Action delegates for events
using LastFrame.Player; // PlayerInputReader (E key)
using TMPro; // TextMeshPro prompt
using UnityEngine; // MonoBehaviour

namespace LastFrame.Level // Level pieces of Last Frame
{
    /// <summary>
    /// A film projector in set 5 (boss fight, issue #11). Each one shows one of Ollie's memories on its screen.
    /// "Mancha la copia" (BossInkFight) drives them: the boss takes the memories at the start, each life it loses
    /// flies back to its projector, and at the end Ollie presses E on the last one to show her last frame.
    /// </summary>
    public class BossProjector : MonoBehaviour // Memory projector
    {
        [Header("Use")]
        [SerializeField] float m_radius = 1.8f; // Distance on the floor to use it (meters)

        [Header("Links")]
        [Tooltip("Where the memory is shown. Empty = child Screen.")]
        [SerializeField] Transform m_screen; // Projection point

        [Header("Projector Sprites")]
        [SerializeField] Sprite m_readySprite; // Off
        [SerializeField] Sprite m_activeSprite; // Showing its memory
        [SerializeField] SpriteRenderer m_body; // Empty = child Visual/Sprite
        [SerializeField] SpriteRenderer m_outline; // Empty = child Visual/Outline
        [SerializeField] TextMeshPro m_prompt; // Empty = child Visual/Prompt
        [SerializeField] SpriteRenderer m_screenLight; // Empty = child Screen/Light (its memory)
        [SerializeField] float m_promptSize = 4.4f; // Size of the prompt letters (the key is bigger)

        static PlayerInputReader s_player; // Ollie (cached)
        bool m_promptStyled; // The prompt already has its look
        bool m_lit; // Showing its memory
        string m_question; // Prompt while it waits for Ollie
        Action m_answer; // What E does (null = nothing to do)

        /// <summary>A memory starts playing on this projector (sound).</summary>
        public event Action<BossProjector> OnProjected; // Rattle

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
        void Update()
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_player = null; } // Domain reload off safe

        // Finds the optional children and hides the prompt and outline.
        void Awake()
        {
            Transform visual = transform.Find("Visual"); // Placeholder root
            if (!m_body && visual) { var t = visual.Find("Sprite"); if (t) m_body = t.GetComponent<SpriteRenderer>(); } // Default body
            if (!m_outline && visual) { var t = visual.Find("Outline"); if (t) m_outline = t.GetComponent<SpriteRenderer>(); } // Default outline
            if (!m_prompt && visual) { var t = visual.Find("Prompt"); if (t) m_prompt = t.GetComponent<TextMeshPro>(); } // Default prompt
            if (!m_screen) m_screen = transform.Find("Screen"); // Default screen
            if (!m_screenLight && m_screen) { var t = m_screen.Find("Light"); if (t) m_screenLight = t.GetComponent<SpriteRenderer>(); } // Default light
            if (m_screenLight) m_screenLight.enabled = false; // Dark until the fight shows it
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
            Vector3 point = ScreenPoint; // Screen
            Gizmos.DrawLine(transform.position, point); // Beam
            Gizmos.DrawWireCube(point, new Vector3(1.5f, 1f, 0.1f)); // Screen
        }
    }
}
