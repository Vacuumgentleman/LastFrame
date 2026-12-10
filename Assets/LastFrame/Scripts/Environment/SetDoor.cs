using System; // Action delegates for events
using System.Collections; // IEnumerator for the exit delay
using LastFrame.Collectibles; // MemoryTape (required tape)
using LastFrame.Core; // SetFlow (next set)
using LastFrame.Player; // PlayerInputReader (E key), PlayerMovement
using TMPro; // TextMeshPro prompt
using UnityEngine; // MonoBehaviour, AudioSource

namespace LastFrame.Level // Level pieces of Last Frame
{
    /// <summary>
    /// The set exit door (issue #10). GDD: the tape is required; without it the door does not open.
    /// When Ollie is close it shows an outline and a prompt; with the tape, E takes her to the next set (SetFlow).
    /// The visual is a placeholder (Oscar's door art goes in the same slots).
    /// </summary>
    public class SetDoor : MonoBehaviour // Exit of each set
    {
        [Header("Use")]
        [SerializeField] float m_radius = 1.8f; // Distance on the floor to use it (meters)
        [Tooltip("On = press E to leave. Off = walking into it is enough (once Ollie has the tape).")]
        [SerializeField] bool m_requireInteract = true; // GDD: E interacts
        [SerializeField] string m_openPrompt = "E · Salir"; // With the tape
        [SerializeField] string m_lockedPrompt = "Necesitas la cinta"; // Without the tape
        [SerializeField] float m_exitDelay = 0.6f; // Seconds between pressing E and loading the next set
        [Tooltip("Open door: walking into the doorway also leaves (05/12).")]
        [SerializeField] bool m_walkThrough = true; // Cross the open door to leave
        [SerializeField] float m_walkThroughRadius = 1f; // Meters from the door center
        [Tooltip("Empty = next set of the run (SetFlow). A scene name = always go there (e.g. 21_Ending from a test copy of set 5).")]
        [SerializeField] string m_nextSceneOverride = ""; // Fixed destination

        [Header("Look (placeholder)")]
        [Tooltip("Door drawing. Empty = child Visual/Sprite.")]
        [SerializeField] SpriteRenderer m_body; // Tinted by state
        [Tooltip("Outline that appears when Ollie is close. Empty = child Visual/Outline.")]
        [SerializeField] SpriteRenderer m_outline; // GDD: outline when the player gets close
        [Tooltip("Prompt above the door. Empty = child Visual/Prompt.")]
        [SerializeField] TextMeshPro m_prompt; // "E · Salir" or "Necesitas la cinta"
        [SerializeField] Color m_lockedColor = new Color(0.35f, 0.25f, 0.22f); // Closed door
        [SerializeField] Color m_openColor = new Color(0.95f, 0.78f, 0.35f); // Open door (warm light)
        [SerializeField] float m_glowSpeed = 4f; // Outline pulse speed

        [Header("Sound")]
        [SerializeField] AudioClip m_openSound; // Door opening
        [SerializeField] AudioClip m_lockedSound; // Locked rattle
        [SerializeField, Range(0f, 1f)] float m_volume = 1f; // Volume

        static PlayerInputReader s_player; // Ollie (cached)
        bool m_leaving; // True once the exit started
        string m_lastPrompt; // Last text sent to the prompt

        /// <summary>Ollie tried the door without the tape.</summary>
        public event Action OnLockedTry; // Tutorial hints, sound
        /// <summary>Ollie leaves the set through this door.</summary>
        public event Action OnExit; // Fade, results, sound

        /// <summary>Extra condition of the set (tutorial: both weapons found). Returns why it is still locked, or null.</summary>
        public static Func<string> ExtraLockReason; // Set by the TutorialDirector
        /// <summary>Why the door is locked right now ("Necesitas la cinta", "Te falta la pluma"...), or null when open.</summary>
        public string LockReason => !MemoryTape.HasTapeOfThisSet ? m_lockedPrompt : ExtraLockReason?.Invoke(); // First missing thing
        public bool IsOpen => LockReason == null; // The tape (and the set extra) opens it

        /// <summary>Drops the letter-effect tags from the prompt (set by the 3D door look).</summary>
        public bool PlainPrompt { get; set; }

        // Finds the optional children and hides the prompt and outline.
        void Awake()
        {
            Transform visual = transform.Find("Visual"); // Placeholder root
            if (!m_body && visual) { var t = visual.Find("Sprite"); if (t) m_body = t.GetComponent<SpriteRenderer>(); } // Default body
            if (!m_outline && visual) { var t = visual.Find("Outline"); if (t) m_outline = t.GetComponent<SpriteRenderer>(); } // Default outline
            if (!m_prompt && visual) { var t = visual.Find("Prompt"); if (t) m_prompt = t.GetComponent<TextMeshPro>(); } // Default prompt
            ShowNear(false); // Hidden until Ollie comes
        }

        // Shows the state, the prompt and listens for E while Ollie is close.
        void Update()
        {
            if (m_body) m_body.color = IsOpen ? m_openColor : m_lockedColor; // Closed or open
            if (m_leaving || GameplayLock.IsLocked) return; // Already leaving, or a cinematic owns the screen
            PlayerInputReader player = FindPlayer(); // Ollie
            bool near = player && IsNear(player.transform.position); // In range?
            ShowNear(near); // Outline and prompt
            if (!near) return; // Nothing else to do
            if (m_prompt) SetPrompt(IsOpen ? LastFrame.GameFeel.KeyIcons.Prompt(m_openPrompt) : LockReason); // What to do (only when it changes: Text Animator)
            if (m_outline) { Color c = m_outline.color; c.a = Mathf.Lerp(0.35f, 1f, (Mathf.Sin(Time.time * m_glowSpeed) + 1f) * 0.5f); m_outline.color = c; } // Glow
            bool pressed = player.InteractPressedThisFrame; // E this frame
            if (IsOpen && m_walkThrough && FlatDistance(player.transform.position) < m_walkThroughRadius) { StartCoroutine(Exit(player)); return; } // Walked into the open doorway
            if (IsOpen && (pressed || !m_requireInteract)) StartCoroutine(Exit(player)); // Leave the set
            else if (!IsOpen && pressed) Locked(); // Tried without the tape
        }

        /// <summary>Leaves the set without the E key (tests, scripted events). Returns false if the door is locked.</summary>
        public bool TryExit()
        {
            if (m_leaving || !IsOpen) return false; // Locked or already leaving
            StartCoroutine(Exit(FindPlayer())); // Go
            return true; // Started
        }

        // Plays the locked feedback.
        void Locked()
        {
            if (m_lockedSound) AudioSource.PlayClipAtPoint(m_lockedSound, transform.position, m_volume); // Rattle
            OnLockedTry?.Invoke(); // Listeners
        }

        // Stops Ollie, plays the door sound and loads the next set.
        IEnumerator Exit(PlayerInputReader player)
        {
            m_leaving = true; // Only once
            if (player) { var move = player.GetComponent<PlayerMovement>(); if (move) move.enabled = false; } // Ollie stops at the door
            if (m_openSound) AudioSource.PlayClipAtPoint(m_openSound, transform.position, m_volume); // Door opens
            if (m_prompt) m_prompt.gameObject.SetActive(false); // No prompt while leaving
            var choice = new LastFrame.UI.SetResults.Choice(); // 09/12: how stealthy she was
            yield return LastFrame.UI.SetResults.Play(choice); // Results before the fade, then continue or retry
            if (choice.Retry) { SetFlow.RetrySet(); yield break; } // Same set again (spends a retry)
            OnExit?.Invoke(); // Listeners
            yield return new WaitForSeconds(m_exitDelay); // Small beat before the load
            if (string.IsNullOrEmpty(m_nextSceneOverride)) SetFlow.LoadNextSet(); // Next set (random order after set 1)
            else SetFlow.LoadScene(m_nextSceneOverride); // Fixed destination
        }

        // Sends a new prompt text only when it changed, so Text Animator effects keep playing.
        void SetPrompt(string text)
        {
            if (text == m_lastPrompt) return; // Same text
            m_lastPrompt = text; // Remember
            var animator = m_prompt.GetComponent<Febucci.TextAnimatorForUnity.TextMeshPro.TextAnimator_TMP>(); // Optional letter effects
            if (PlainPrompt && text != null) text = System.Text.RegularExpressions.Regex.Replace(text, @"</?(bounce|wave|shake|wiggle|rainb|fade|pend|incr|dangle|swing|rot|slide)\b[^>]*>", ""); // Steady letters (05/12: they scattered and could not be read)
            if (animator) animator.SetText(text); else m_prompt.text = text; // With or without Text Animator (it owns the mesh: never just disable it)
        }

        // Shows or hides the outline and the prompt.
        void ShowNear(bool near)
        {
            if (m_outline) m_outline.enabled = near; // GDD: outline when close
            if (m_prompt) m_prompt.gameObject.SetActive(near); // Prompt only when close
        }

        float FlatDistance(Vector3 p) { Vector3 d = p - transform.position; d.y = 0f; return Mathf.Abs(p.y - transform.position.y) > 2f ? 99f : d.magnitude; } // Doorway check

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
            if (!s_player) s_player = FindFirstObjectByType<PlayerInputReader>(); // Unity null check (no ??)
            return s_player; // Ollie or null
        }

        // Shows the use radius in the Scene view.
        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.95f, 0.78f, 0.35f, 0.8f); // Warm
            Gizmos.DrawWireSphere(transform.position, m_radius); // Radius
        }
    }
}
