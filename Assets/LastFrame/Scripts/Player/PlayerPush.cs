using UnityEngine; // MonoBehaviour, CharacterController, Rigidbody

namespace LastFrame.Player // Player scripts of Last Frame
{
    /// <summary>
    /// Lets Ollie push loose props (boxes, bins, cans) by walking into them. A CharacterController does not push
    /// rigidbodies on its own. The push follows her speed, so walking nudges a box and running kicks it into
    /// the wall, which makes noise (NoisyProp).
    /// </summary>
    [RequireComponent(typeof(CharacterController))] // Gets the controller hits
    public class PlayerPush : MonoBehaviour // Push loose props
    {
        [Tooltip("Push speed relative to her own speed (1 = the prop moves as fast as she walks into it).")]
        [SerializeField] float m_pushFactor = 1.1f; // A bit more than her speed, so it leaves her
        [Tooltip("Props heavier than this (kg) do not move.")]
        [SerializeField] float m_maxMass = 20f; // Furniture stays put

        CharacterController m_controller; // Her capsule

        void Awake() => m_controller = GetComponent<CharacterController>(); // Required component

        // Called by the CharacterController when it walks into a collider.
        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            Rigidbody body = hit.collider.attachedRigidbody; // Loose prop?
            if (body == null || body.isKinematic || body.mass > m_maxMass) return; // Fixed or too heavy
            if (hit.moveDirection.y < -0.3f) return; // Standing on it, not pushing
            Vector3 dir = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z); // Flat push
            if (dir.sqrMagnitude < 0.01f) return;
            float speed = new Vector3(m_controller.velocity.x, 0f, m_controller.velocity.z).magnitude * m_pushFactor; // Her speed
            Vector3 v = body.linearVelocity; // Keep falling / bouncing
            Vector3 push = dir.normalized * speed; // Along her walk
            body.linearVelocity = new Vector3(push.x, v.y, push.z); // Slides away from her
        }
    }
}
