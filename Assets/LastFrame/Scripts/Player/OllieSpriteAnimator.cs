using LastFrame.Collectibles; // Collectible (pickup event)
using LastFrame.Weapons; // WeaponSwitcher, Weapon, InkPen, CorrectorMelee
using UnityEngine; // MonoBehaviour, Animator, SpriteRenderer

namespace LastFrame.Player // Player scripts of Last Frame
{
    /// <summary>
    /// Plays Ollie's spritesheet animations (Oscar's sheet, clips in Art/Animations/Ollie, controller AC_Ollie).
    /// Picks the state from the game: idle, walk, run, crouched, sneaking, pen or corrector attack, pickup and death,
    /// and the view: front (coming toward the camera or sideways) or back (walking away from it). The drawings face right,
    /// so the sprite is mirrored when she goes left. Put it on the object with the SpriteRenderer and the Animator.
    /// The clips can be retimed or redrawn freely: this script only plays them by state name.
    /// </summary>
    [RequireComponent(typeof(Animator))] // Plays the clips
    [RequireComponent(typeof(SpriteRenderer))] // Shows the frames
    public class OllieSpriteAnimator : MonoBehaviour // Ollie's 2D animation driver
    {
        [Tooltip("Speed (m/s) below which she counts as standing still.")]
        [SerializeField] float m_moveThreshold = 0.25f; // Ignore tiny slides
        [Tooltip("How much of the movement must point away from the camera to show her back (0-1).")]
        [SerializeField, Range(0f, 1f)] float m_backThreshold = 0.45f; // Mostly away = back view
        [Tooltip("Walk speed (m/s) at which the walk clip plays at normal speed; faster or slower walking speeds the clip up or down.")]
        [SerializeField] float m_walkClipSpeed = 3f; // PlayerMovement walk speed
        [Tooltip("Seconds the pickup animation blocks the others.")]
        [SerializeField] float m_pickupTime = 0.42f; // Recoger: 5 frames at 12 fps
        [Tooltip("Seconds an attack animation blocks the others.")]
        [SerializeField] float m_attackTime = 0.45f; // Pluma / Corrector: 9 frames at 20 fps

        Animator m_animator; // Plays the clips
        SpriteRenderer m_sprite; // Flipped to face left
        PlayerMovement m_movement; // Walk / run / crouch state
        CharacterController m_controller; // Real velocity (direction of travel)
        PlayerHealth m_health; // Death
        WeaponSwitcher m_weapons; // Current weapon (attack detection)
        PlayerInputReader m_input; // Mouse position (face the attack)
        Weapon m_trackedWeapon; // Weapon whose cooldown is watched
        bool m_weaponWasReady = true; // Cooldown state last frame
        bool m_back; // Showing her back
        bool m_left; // Facing left (mirrored)
        string m_current; // State playing now
        string m_action; // Pickup / attack playing, if any
        float m_actionEnd; // When that action ends
        bool m_dead; // Death played

        public string CurrentState => m_current; // For tests and debug

        // Caches everything from Ollie's root.
        void Awake()
        {
            m_animator = GetComponent<Animator>(); // Required component
            m_sprite = GetComponent<SpriteRenderer>(); // Required component
            m_movement = GetComponentInParent<PlayerMovement>(); // Ollie's root scripts
            m_controller = GetComponentInParent<CharacterController>();
            m_health = GetComponentInParent<PlayerHealth>();
            m_weapons = GetComponentInParent<WeaponSwitcher>();
            m_input = GetComponentInParent<PlayerInputReader>();
            if (!GetComponent<OllieFootsteps>()) gameObject.AddComponent<OllieFootsteps>(); // Steps in time with the drawings
        }

        void OnEnable() => Collectible.OnAnyCollected += HandleCollected; // Pickup animation
        void OnDisable() => Collectible.OnAnyCollected -= HandleCollected;

        // She picked something up: short reach-and-crouch animation.
        void HandleCollected(Collectible item, GameObject player)
        {
            if (!m_movement || player != m_movement.gameObject) return; // Someone else
            StartAction("Recoger", m_pickupTime, false); // Single view drawing
        }

        // Chooses and plays the state every frame.
        void Update()
        {
            if (m_dead) return; // Death holds its last frame
            if (m_health && m_health.IsDead) { m_dead = true; m_animator.speed = 1f; Play("Morir"); return; } // Erased

            Vector3 velocity = m_controller ? m_controller.velocity : Vector3.zero; velocity.y = 0f; // Direction of travel
            bool moving = velocity.magnitude > m_moveThreshold; // Really moving
            if (moving) FaceTowards(velocity); // Front/back and left/right from where she goes

            DetectAttack(); // Pen / corrector started this frame?
            if (m_action != null && Time.time < m_actionEnd) { m_sprite.flipX = m_left; return; } // Let the action finish
            m_action = null; // Back to movement

            string state; float speed = 1f; // Clip and its speed
            string view = m_back ? "Espalda" : "Frente"; // Which drawing set
            if (m_movement && m_movement.IsCrouching) state = moving ? $"Sigilo_{view}" : "Agachada_Quieta"; // Sneaking or still
            else if (moving && m_movement && m_movement.IsRunning) state = $"Correr_{view}"; // Running
            else if (moving) { state = $"Caminar_{view}"; speed = Mathf.Clamp(velocity.magnitude / Mathf.Max(0.1f, m_walkClipSpeed), 0.5f, 1.5f); } // Walking, synced to her speed
            else state = $"Idle_{view}"; // Standing
            m_animator.speed = speed; // Walk sync, 1 for the rest
            m_sprite.flipX = m_left; // Drawings face right
            Play(state); // Only restarts when the state changes
        }

        // Front or back view and left/right from a world direction, relative to the game camera.
        void FaceTowards(Vector3 direction)
        {
            var cam = Camera.main; if (!cam) return; // No camera: keep the last view
            Vector3 forward = cam.transform.forward; forward.y = 0f; forward.Normalize(); // Away from the camera on the floor
            Vector3 right = cam.transform.right; right.y = 0f; right.Normalize(); // Screen right on the floor
            Vector3 dir = direction.normalized; // Unit direction
            float away = Vector3.Dot(dir, forward), side = Vector3.Dot(dir, right); // How much away / sideways
            m_back = away > m_backThreshold; // Mostly walking away: her back
            if (Mathf.Abs(side) > 0.15f) m_left = side < 0f; // Clear left/right: turn (straight up/down keeps the last side)
        }

        // An attack starts when the current weapon's cooldown starts (weapons have no attack event).
        void DetectAttack()
        {
            Weapon weapon = m_weapons ? m_weapons.Current : null; // Weapon in her hands
            if (weapon != m_trackedWeapon) { m_trackedWeapon = weapon; m_weaponWasReady = weapon == null || weapon.IsReady; } // Switched: start watching it
            if (!weapon) return; // Unarmed
            bool ready = weapon.IsReady; // Cooldown over?
            if (m_weaponWasReady && !ready) // Cooldown just started: it attacked
            {
                FaceMouse(); // Turn to where she aimed
                string kind = weapon is InkPen ? "Pluma" : "Corrector"; // Ranged pen or melee corrector
                StartAction(kind, m_attackTime, true); // With front/back view
            }
            m_weaponWasReady = ready; // Remember for next frame
        }

        // Faces the point under the mouse on her floor (where the pen shot went).
        void FaceMouse()
        {
            var cam = Camera.main; if (!cam || !m_input || !m_movement) return; // Nothing to aim with
            Ray ray = cam.ScreenPointToRay(m_input.PointerPosition); // Mouse ray
            var floor = new Plane(Vector3.up, m_movement.transform.position); // Her floor
            if (floor.Raycast(ray, out float t)) { Vector3 to = ray.GetPoint(t) - m_movement.transform.position; to.y = 0f; if (to.sqrMagnitude > 0.04f) FaceTowards(to); } // Turn toward it
        }

        // Plays a one-shot action (pickup, attack) that blocks movement animations for a moment.
        void StartAction(string baseName, float duration, bool withView)
        {
            m_action = withView ? $"{baseName}_{(m_back ? "Espalda" : "Frente")}" : baseName; // Clip name
            m_actionEnd = Time.time + duration; // Until when
            m_animator.speed = 1f; // Actions at their own pace
            m_sprite.flipX = m_left; // Drawings face right
            Play(m_action, true); // Always from the first frame
        }

        // Plays a state by name (only when it changes, unless forced).
        void Play(string state, bool restart = false)
        {
            if (state == m_current && !restart) return; // Already playing
            m_current = state; // Remember
            m_animator.Play(state, 0, 0f); // From the start
        }
    }
}
