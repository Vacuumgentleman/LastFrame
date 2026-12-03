using System; // Action delegates for events
using System.Collections.Generic; // List of renderers
using LastFrame.Core; // IDamageable, IInkTarget, DamageInfo
using Senses2026; // ISentry, FOV (Senses security camera)
using UnityEngine; // MonoBehaviour, BoxCollider

namespace LastFrame.Enemies // Enemy scripts of Last Frame
{
    /// <summary>
    /// Ink blindness of a security camera (issue #17). GDD: a drop of ink blinds it for 2.5 s; cameras cannot be destroyed.
    /// While blind the camera's sentry is off (no detection, so CameraAlarm stays quiet), its beam is hidden and an ink stain covers the lens.
    /// Adds a small hit box on the Ignore Raycast layer so the drop can hit it without blocking anyone's view.
    /// Put it on the camera object (the one with the Senses sentry script).
    /// </summary>
    [DisallowMultipleComponent] // One blindness per camera
    public class CameraInkBlind : MonoBehaviour, IDamageable, IInkTarget // Ink hit receiver
    {
        [SerializeField] float m_blindTime = 2.5f; // GDD: blindTime 2.5 s
        [Tooltip("Hit box around the camera body (local size). Bigger than the model so the drop is easy to land.")]
        [SerializeField] Vector3 m_hitBoxSize = new Vector3(0.8f, 0.7f, 1f); // Meters
        [Tooltip("Ink stain shown on the lens while blind (optional).")]
        [SerializeField] SpriteRenderer m_inkStain; // Placeholder stain
        [SerializeField] float m_stainFadeTime = 0.5f; // The stain fades out in the last part of the blindness

        Behaviour m_sentry; // Senses camera script (sweep + detection)
        readonly List<Renderer> m_floorBeam = new List<Renderer>(); // Senses FOV meshes (found once)
        readonly List<Renderer> m_beam = new List<Renderer>(); // Beam renderers to hide (floor beam and cone lines)
        readonly List<bool> m_beamWasOn = new List<bool>(); // Their state before the blindness
        Behaviour m_coneDisplay; // VisionConeDisplay (redraws the cone every frame)
        BoxCollider m_hitBox; // What the drop hits
        Color m_stainColor; // Stain color at full strength

        public bool IsBlind { get; private set; } // True while blinded
        public bool IsShutDown { get; private set; } // True once turned off for good
        public float BlindTimeLeft { get; private set; } // Seconds left
        public Vector3 InkAimPoint => m_hitBox ? m_hitBox.bounds.center : transform.position; // IInkTarget: the pen aims here

        public event Action OnBlinded; // Splash sound, hint
        public event Action OnRecovered; // Camera back on

        // Finds the sentry and the beam, and builds the hit box.
        void Awake()
        {
            foreach (var b in GetComponents<MonoBehaviour>()) if (b is ISentry && !(b is EnemyAI)) { m_sentry = b; break; } // Camera sentry
            m_coneDisplay = GetComponent<VisionConeDisplay>(); // Optional cone line
            Transform root = transform; // Climb to this camera's own prefab root (not a scene folder, not a parent holding other cameras)
            while (root.parent && !root.parent.name.StartsWith("---") && root.parent.GetComponentsInChildren<CameraInkBlind>(true).Length <= 1) root = root.parent; // Stop before shared parents
            foreach (var fov in root.GetComponentsInChildren<FOV>(true)) { var r = fov.GetComponent<Renderer>(); if (r) m_floorBeam.Add(r); } // Floor beam (Senses FOV mesh)
            BuildHitBox(); // Target for the drop
            if (m_inkStain) { m_stainColor = m_inkStain.color; m_inkStain.enabled = false; } // Hidden until hit
        }

        /// <summary>Ink blinds the camera; other hits (corrector) do nothing: cameras cannot be destroyed.</summary>
        public void TakeDamage(DamageInfo info)
        {
            if (info.Type != DamageType.Ink) return; // Only ink
            Blind(m_blindTime); // 2.5 s
        }

        /// <summary>Blinds the camera for the given seconds (a new drop restarts the time).</summary>
        public void Blind(float seconds)
        {
            BlindTimeLeft = Mathf.Max(BlindTimeLeft, seconds); // Restart, never shorten
            if (IsBlind) return; // Already blind
            IsBlind = true; // Start
            if (m_sentry) m_sentry.enabled = false; // No sweep, no detection (CameraAlarm reads the sentry state)
            if (m_coneDisplay) m_coneDisplay.enabled = false; // Stop redrawing the cone
            CollectBeam(); // Cone lines are created in VisionConeDisplay.Start, after this Awake: look for them now
            m_beamWasOn.Clear(); // Remember and hide the beam
            foreach (var r in m_beam) { m_beamWasOn.Add(r && r.enabled); if (r) r.enabled = false; } // Hide
            if (m_inkStain) { m_inkStain.enabled = true; m_inkStain.color = m_stainColor; } // Stain on the lens
            OnBlinded?.Invoke(); // Listeners
        }

        /// <summary>Turns the camera off for good (boss defeated): no sweep, no beam, no alarm, no stain.</summary>
        public void ShutDown()
        {
            if (IsShutDown) return; // Already off
            if (!IsBlind) Blind(1f); // Hide beam and stop the sentry (same path as the ink)
            IsShutDown = true; // Never recover
            if (m_inkStain) m_inkStain.enabled = false; // Clean lens: it is off, not inked
        }

        // Floor beam plus every line renderer under the camera (green/red cone lines).
        void CollectBeam()
        {
            m_beam.Clear(); // Fresh list
            m_beam.AddRange(m_floorBeam); // Senses FOV meshes
            foreach (var lr in GetComponentsInChildren<LineRenderer>(true)) m_beam.Add(lr); // Cone lines (created at runtime)
        }

        // Counts the blindness down and fades the stain at the end.
        void Update()
        {
            if (!IsBlind || IsShutDown) return; // Watching normally, or off for good
            BlindTimeLeft -= Time.deltaTime; // Tick
            if (m_inkStain && BlindTimeLeft < m_stainFadeTime) { Color c = m_stainColor; c.a *= Mathf.Clamp01(BlindTimeLeft / m_stainFadeTime); m_inkStain.color = c; } // Fade out
            if (BlindTimeLeft <= 0f) Recover(); // Back on
        }

        // Turns the camera back on.
        void Recover()
        {
            IsBlind = false; // Done
            BlindTimeLeft = 0f; // Clean
            if (m_sentry) m_sentry.enabled = true; // Sweep and detection back
            if (m_coneDisplay) m_coneDisplay.enabled = true; // Cone line back
            for (int i = 0; i < m_beam.Count && i < m_beamWasOn.Count; i++) if (m_beam[i]) m_beam[i].enabled = m_beamWasOn[i]; // Beam as it was
            if (m_inkStain) m_inkStain.enabled = false; // Clean lens
            OnRecovered?.Invoke(); // Listeners
        }

        // Child box around the camera body on Ignore Raycast: the drop collides with it, sight raycasts ignore it.
        void BuildHitBox()
        {
            var go = new GameObject("InkHitBox") { layer = 2 }; // Ignore Raycast layer
            go.transform.SetParent(transform, false); // Moves with the camera sweep
            m_hitBox = go.AddComponent<BoxCollider>(); // Solid, so the drop's OnCollisionEnter fires
            var mesh = GetComponent<MeshFilter>(); // Camera body
            Vector3 center = mesh && mesh.sharedMesh ? mesh.sharedMesh.bounds.center : Vector3.zero; // Body center (local)
            m_hitBox.center = center; // Around the body
            Vector3 s = transform.lossyScale; // Undo the camera scale so the size is in meters
            m_hitBox.size = new Vector3(m_hitBoxSize.x / Mathf.Max(0.001f, Mathf.Abs(s.x)), m_hitBoxSize.y / Mathf.Max(0.001f, Mathf.Abs(s.y)), m_hitBoxSize.z / Mathf.Max(0.001f, Mathf.Abs(s.z))); // Local size
        }

        // Shows the hit box size in the Scene view.
        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.2f, 0.35f, 0.8f); // Ink blue
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one); // Camera space, meters
            Gizmos.DrawWireCube(Vector3.zero, m_hitBoxSize); // Approximate box
        }
    }
}
