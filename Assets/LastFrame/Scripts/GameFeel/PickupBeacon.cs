using LastFrame.Collectibles; // Collectible, InkPickup, HeartPickup
using LastFrame.Player; // InkAmmo, PlayerHealth
using System.Collections.Generic; // List
using UnityEngine; // MonoBehaviour, MeshRenderer

namespace LastFrame.GameFeel // Game feel (Feel) of Last Frame
{
    /// <summary>
    /// Makes an important pickup stand out (08/12: the memory tape was small and dark, easy to miss; the ink pots and the hearts too).
    /// Each one has its color: gold for the tape, purple for the ink, red for the hearts. The ink and the hearts shine less when Ollie does not need them.
    /// Rays that turn behind the model, a halo on the floor, a glint every now and then, and a heartbeat that makes
    /// the model bigger and smaller. Everything is built in Start with a few quads.
    /// The rays are drawn right before the model (render queue), so they never cut through it while it turns.
    /// </summary>
    public class PickupBeacon : MonoBehaviour // Eye-catching pickup
    {
        [Header("Model")]
        [Tooltip("Model that beats. Empty = child named \"Model3D\".")]
        [SerializeField] Transform m_model; // Beating part
        [SerializeField] float m_modelScale = 1.35f; // A bit bigger than before
        [SerializeField, Range(0f, 0.5f)] float m_beat = 0.14f; // How much it grows
        [SerializeField] float m_beatSpeed = 3.2f; // Beats
        [SerializeField] float m_floatHeight = 0.08f; // Up and down (meters)
        [SerializeField] float m_centerHeight = 0.85f; // Middle of the model over the floor (meters)

        [Header("Light")]
        [SerializeField] Color m_color = new Color(1f, 0.78f, 0.4f); // Gold
        [SerializeField] float m_intensity = 1.2f; // Above 1 the bloom catches it
        [SerializeField] float m_raysSize = 2f; // Meters
        [SerializeField] float m_raysTurn = 22f; // Degrees per second
        [SerializeField] float m_floorSize = 2.4f; // Halo on the floor (meters, 0 = none)
        [SerializeField] float m_glintEvery = 1.5f; // Seconds between glints
        [Tooltip("Ink and hearts: how much it shines when Ollie is full and does not need it. 1 = always the same.")]
        [SerializeField, Range(0f, 1f)] float m_shineIfFull = 1f; // Calm when it is not needed

        [Header("Materials (LastFrame/FX/Additive)")]
        [SerializeField] Material m_raysMaterial; // Rays
        [SerializeField] Material m_glowMaterial; // Round glow
        [SerializeField] Material m_starMaterial; // Glint

        const int k_raysQueue = 2455; // After the set
        const int k_modelQueue = 2460; // After the rays: it always covers them
        static readonly int s_baseColor = Shader.PropertyToID("_BaseColor"); // Color of each quad
        static Mesh s_quad; // Shared

        MeshRenderer m_rays, m_rays2, m_floor, m_star; // Quads
        MaterialPropertyBlock m_block; // Colors without new materials
        Vector3 m_modelBase, m_modelPos; // Model at rest
        Material m_raysBehind; // Copy of the rays material drawn before the model
        float m_phase; // Random start
        Collectible m_pickup; // What it lights up
        InkAmmo m_ink; PlayerHealth m_hearts; // Ollie, only for the ink and the hearts
        float m_shine = 1f; // How much it shines now
        bool m_hidden; // Taken, coming back later (infinite ink pot)
        Camera m_cam; // To face it

        /// <summary>Every beacon awake now (the dark of the boss fight leaves a hole on each one).</summary>
        public static readonly List<PickupBeacon> All = new List<PickupBeacon>(); // Live list

        /// <summary>True while the pickup can be seen and taken.</summary>
        public bool IsShown => !m_hidden; // Not taken

        /// <summary>Middle of the model, in the world.</summary>
        public Vector3 Center => transform.position + Vector3.up * m_centerHeight; // Where the eye goes

        // Joins the list.
        void OnEnable() => All.Add(this); // Awake

        // Leaves the list.
        void OnDisable() => All.Remove(this); // Asleep

        // Builds the quads.
        void Start()
        {
            if (!m_model) m_model = transform.Find("Model3D"); // Default model
            if (m_model) { m_modelBase = m_model.localScale * m_modelScale; m_modelPos = m_model.localPosition; } // At rest
            m_block = new MaterialPropertyBlock(); // Reused
            m_phase = Random.value * 5f; // Desync
            m_pickup = GetComponent<Collectible>(); // Tape, ink or heart
            if (m_pickup is InkPickup) m_ink = FindAnyObjectByType<InkAmmo>(); // To know if she needs ink
            if (m_pickup is HeartPickup) m_hearts = FindAnyObjectByType<PlayerHealth>(); // Or a heart
            if (m_raysMaterial) m_raysBehind = new Material(m_raysMaterial) { renderQueue = k_raysQueue }; // Before the model
            if (m_model) foreach (var r in m_model.GetComponentsInChildren<MeshRenderer>()) foreach (var m in r.materials) m.renderQueue = k_modelQueue; // Over the rays
            m_floor = NewQuad("Halo del piso", m_glowMaterial); // Lying on the floor
            m_rays = NewQuad("Rayos", m_raysBehind); // Turn one way
            m_rays2 = NewQuad("Rayos 2", m_raysBehind); // Turn the other way
            m_star = NewQuad("Destello", m_starMaterial); // Glint
        }

        // Frees the material copy.
        void OnDestroy()
        {
            if (m_raysBehind) Destroy(m_raysBehind); // No leak
        }

        // One quad with a material (null if it is missing).
        MeshRenderer NewQuad(string name, Material material)
        {
            if (!material) return null; // Not assigned
            if (!s_quad) s_quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx"); // Unity's quad
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); // Empty quad
            go.transform.SetParent(transform, false); // Goes away with the pickup
            go.GetComponent<MeshFilter>().sharedMesh = s_quad; // Shape
            var renderer = go.GetComponent<MeshRenderer>(); // Look
            renderer.sharedMaterial = material; // Additive
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // Light casts no shadow
            renderer.receiveShadows = false; // Nor receives it
            return renderer; // Ready
        }

        // Animates everything (real time: it also moves during the camera shots).
        void LateUpdate()
        {
            if (!m_cam) m_cam = Camera.main; // Find it once
            if (!m_cam) return; // Not yet
            if (m_pickup && m_pickup.IsCollected != m_hidden) Hide(!m_hidden); // Taken, or back again
            if (m_hidden) return; // Nothing to show
            m_shine = Mathf.MoveTowards(m_shine, IsNeeded ? 1f : m_shineIfFull, Time.unscaledDeltaTime * 2f); // More when she needs it
            float t = Time.unscaledTime + m_phase; // Clock
            float beat = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * m_beatSpeed * 0.5f)), 3f); // 0..1, quick beats
            if (m_model) // Heartbeat and float
            {
                m_model.localScale = m_modelBase * (1f + m_beat * beat * m_shine); // Bigger and smaller
                m_model.localPosition = m_modelPos + Vector3.up * (Mathf.Sin(t * 2f) * m_floatHeight); // Up and down
            }

            Quaternion face = m_cam.transform.rotation; // Facing the camera
            Vector3 toward = m_cam.transform.forward; // Away from the camera
            Vector3 center = transform.position + Vector3.up * m_centerHeight; // Middle of the model
            float size = m_raysSize * (1f + 0.1f * beat); // Rays beat too
            Put(m_rays, center, face * Quaternion.Euler(0f, 0f, t * m_raysTurn), size, size, 0.6f + 0.3f * beat); // Rays
            Put(m_rays2, center, face * Quaternion.Euler(0f, 0f, 18f - t * m_raysTurn * 0.6f), size * 0.75f, size * 0.75f, 0.35f); // Rays back
            if (m_floorSize > 0f) Put(m_floor, transform.position + Vector3.up * 0.04f, Quaternion.Euler(90f, 0f, 0f), m_floorSize, m_floorSize, 0.4f + 0.15f * beat); // Floor

            float cycle = t / Mathf.Max(0.3f, m_glintEvery); // Glints so far
            float k = Mathf.Clamp01((cycle - Mathf.Floor(cycle)) * m_glintEvery / 0.45f); // This one: 0..1 in 0.45 s
            float glint = Mathf.Sin(k * Mathf.PI); // Grows and shrinks
            int spot = (int)Mathf.Floor(cycle) % 3; // Another place each time
            Vector3 at = spot == 0 ? new Vector3(0.28f, 0.22f) : spot == 1 ? new Vector3(-0.3f, 0.1f) : new Vector3(0.1f, -0.2f); // Around the model
            Put(m_star, center - toward * 0.8f + face * at, face * Quaternion.Euler(0f, 0f, k * 60f), 0.95f * glint, 0.95f * glint, glint); // Glint
        }

        // True when Ollie has room for it (the tape is always needed).
        bool IsNeeded => m_ink ? m_ink.Current < m_ink.Max : !m_hearts || m_hearts.Hearts < m_hearts.MaxHearts;

        // Hides or shows the model and its light (an infinite ink pot that comes back later).
        void Hide(bool hide)
        {
            m_hidden = hide; // Remember
            if (m_model) m_model.gameObject.SetActive(!hide); // Model
            foreach (var quad in new[] { m_rays, m_rays2, m_floor, m_star }) if (quad) quad.enabled = !hide; // Light
        }

        // Places one quad and sets its light.
        void Put(MeshRenderer quad, Vector3 position, Quaternion rotation, float width, float height, float alpha)
        {
            if (!quad) return; // Missing material
            quad.transform.SetPositionAndRotation(position, rotation); // Where
            quad.transform.localScale = new Vector3(width, height, 1f); // Size
            Color c = m_color * m_intensity; // Bright
            c.a = alpha * m_shine; // How visible
            m_block.SetColor(s_baseColor, c); // Color
            quad.SetPropertyBlock(m_block); // Apply
        }
    }
}
