using System; // Action, Array
using Senses2026; // Noise
using UnityEngine; // MonoBehaviour, Sprite

namespace LastFrame.Player // Player scripts of Last Frame
{
    /// <summary>
    /// Ollie's footsteps, in time with her drawings (08/12): the noise (with its wave) and the sound come out when a foot lands.
    /// Before, the noise came from the steps of the hidden 3D dummy of the Senses kit, so it did not match what the player sees.
    /// How loud each step is does not change (FootstepNoiseLevels). Added at runtime by the OllieSpriteAnimator.
    /// </summary>
    [RequireComponent(typeof(OllieSpriteAnimator))] // Knows what she is doing
    public class OllieFootsteps : MonoBehaviour // Steps in time with the drawings
    {
        static readonly int[] k_walkFrames = { 2, 6 }; // Drawings where a foot lands (number at the end of the sprite name)
        static readonly int[] k_runFrames = { 2, 6 }; // Running
        static readonly int[] k_sneakFrames = { 3, 7 }; // Crouching
        const float k_walkDb = 30f, k_runDb = 60f, k_sneakDb = 10f; // Same values as the Senses clips
        const float k_minSpeed = 0.4f; // Slower than this (m/s) is standing still
        const float k_minGap = 0.15f; // Seconds between two steps at least
        const float k_maxGap = 0.9f, k_maxGapRunning = 0.5f; // Seconds moving without a step at most (attacking while she walks is not silent)

        OllieSpriteAnimator m_animator; // Animation playing
        SpriteRenderer m_renderer; // Drawing on screen
        PlayerMovement m_movement; // Walk / run / crouch
        CharacterController m_controller; // Real speed
        Noise m_noise; // Ollie's Senses noise
        Animator m_dummy; // Hidden 3D dummy
        Sprite m_last; // Drawing of the last frame
        float m_wait; // Seconds moving since the last step

        /// <summary>A foot landed (step sound).</summary>
        public static event Action OnStep; // For the audio

        // Caches everything from Ollie's root.
        void Awake()
        {
            m_animator = GetComponent<OllieSpriteAnimator>(); // Required component
            m_renderer = GetComponent<SpriteRenderer>(); // Her drawing
            m_movement = GetComponentInParent<PlayerMovement>(); // Ollie's root scripts
            m_controller = GetComponentInParent<CharacterController>(); // Speed
            m_noise = GetComponentInParent<Noise>(); // Noise
            if (m_movement) m_dummy = m_movement.GetComponent<Animator>(); // The dummy is on the root
        }

        void OnEnable() { if (m_dummy) m_dummy.fireEvents = false; } // The dummy's steps make no noise any more
        void OnDisable() { if (m_dummy) m_dummy.fireEvents = true; } // Back to the old steps

        // After the animation changed the drawing: did a foot land?
        void LateUpdate()
        {
            bool landed = m_renderer.sprite != m_last && IsLanding(m_renderer.sprite); // New drawing with a foot on the floor
            m_last = m_renderer.sprite; // Remember
            if (!m_movement || !m_controller || !m_movement.IsGrounded) return; // In the air
            Vector3 velocity = m_controller.velocity; velocity.y = 0f; // Speed on the floor
            if (velocity.magnitude < k_minSpeed) return; // Standing still

            m_wait += Time.deltaTime; // Time moving
            if (landed && m_wait >= k_minGap || m_wait >= (m_movement.IsRunning ? k_maxGapRunning : k_maxGap)) Step(); // Foot down, or too long without one
        }

        // True if the drawing shows a foot landing in the animation playing now.
        bool IsLanding(Sprite sprite)
        {
            string state = m_animator.CurrentState; // Walk, run, sneak...
            if (!sprite || state == null) return false; // Nothing yet
            int[] frames = state.StartsWith("Caminar") ? k_walkFrames : state.StartsWith("Correr") ? k_runFrames : state.StartsWith("Sigilo") ? k_sneakFrames : null; // Its landing drawings
            if (frames == null) return false; // Not walking
            string name = sprite.name; // "Ollie_Caminar_Frente_2"
            return int.TryParse(name.Substring(name.LastIndexOf('_') + 1), out int frame) && Array.IndexOf(frames, frame) >= 0; // Is it one of them?
        }

        // One step: noise for the enemies (and its wave) and sound.
        void Step()
        {
            m_wait = 0f; // Count again
            if (m_noise) m_noise.ReleaseNoise(m_movement.IsCrouching ? k_sneakDb : m_movement.IsRunning ? k_runDb : k_walkDb); // FootstepNoiseLevels turns it into meters
            OnStep?.Invoke(); // Sound
        }
    }
}
