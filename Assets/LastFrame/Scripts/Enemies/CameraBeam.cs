using LastFrame.GameFeel; // FeelPopups (font), UIJuice
using TMPro; // TextMeshPro
using UnityEngine; // MonoBehaviour, Mesh

namespace LastFrame.Enemies // Enemy scripts of Last Frame
{
    /// <summary>
    /// How a security camera shows where it looks (08/12: it was a neon outline that did not match the sets).
    /// A soft light on the floor, like a film projector, with the real reach of the camera (VisionConeDisplay).
    /// Warm white while it is calm, amber while it sees Ollie, and an exclamation mark over the camera when it calls the guards.
    /// </summary>
    [RequireComponent(typeof(VisionConeDisplay))] // Where it sees
    [DefaultExecutionOrder(100)] // After the vision was computed
    public class CameraBeam : MonoBehaviour // Light of a security camera
    {
        [SerializeField] Material m_material; // LastFrame/FX/Beam
        [SerializeField, ColorUsage(true, true)] Color m_calmColor = new Color(1f, 0.93f, 0.78f, 0.2f); // Projector white (alpha = strength)
        [SerializeField, ColorUsage(true, true)] Color m_seenColor = new Color(1f, 0.5f, 0.06f, 0.36f); // Amber
        [SerializeField] float m_colorSpeed = 9f; // How fast it changes
        [SerializeField] float m_reachSpeed = 14f; // How fast the shape follows the walls
        [Tooltip("Faint light from the lens down to the floor.")]
        [SerializeField] bool m_lensLight = false; // Optional
        [SerializeField, Range(0f, 1f)] float m_lensStrength = 0.5f; // Of the floor light
        [SerializeField] Color m_signColor = new Color(1f, 0.3f, 0.25f); // Exclamation mark
        [SerializeField] float m_signHeight = 1.3f; // Meters over the camera

        const int k_rings = 8; // Points along each ray
        static readonly int s_baseColor = Shader.PropertyToID("_BaseColor"); // Color of the light

        VisionConeDisplay m_cone; // Where it sees
        CameraAlarm m_alarm; // What it knows
        Transform m_lens; // Where the light comes from
        Mesh m_mesh; MeshRenderer m_renderer; MaterialPropertyBlock m_block; // Light
        Vector3[] m_points; Vector3[] m_border; Color[] m_colors; // Reused buffers
        float[] m_reach; // Length of each ray on screen (smooth)
        Color m_color; // Color on screen
        TextMeshPro m_sign; // Exclamation mark
        float m_signTime = -1f; // Seconds on screen (-1 = hidden)
        Camera m_cam; // To face it

        /// <summary>True while the soft light replaces the old outline.</summary>
        public bool IsReady => m_material; // Needs the material

        // Finds the camera parts.
        void Start()
        {
            m_cone = GetComponent<VisionConeDisplay>(); // Required component
            m_alarm = GetComponent<CameraAlarm>(); // Optional
            foreach (Transform child in transform) if (child.name.Contains("LensPoint")) m_lens = child; // Lens
            if (!m_lens) m_lens = transform; // Or the camera itself
            m_color = m_calmColor; // Calm
            m_block = new MaterialPropertyBlock(); // Reused
        }

        // Removes the light with the camera.
        void OnDestroy()
        {
            if (m_renderer) Destroy(m_renderer.gameObject); // It has no parent
            if (m_mesh) Destroy(m_mesh); // No leak
            if (m_sign) Destroy(m_sign.gameObject); // Sign
        }

        void OnDisable() { if (m_renderer) m_renderer.enabled = false; if (m_sign) m_sign.gameObject.SetActive(false); } // Off

        // Redraws the light and the sign.
        void LateUpdate()
        {
            bool on = m_material && m_cone.IsShown && m_cone.RayLengths != null; // Blind and broken cameras show nothing
            if (on && !m_renderer) Build(m_cone.RayLengths.Length); // First time
            if (m_renderer) m_renderer.enabled = on; // Toggle
            UpdateSign(on && m_alarm && m_alarm.IsCalling); // Exclamation mark
            if (!on) return; // Nothing else

            float k = 1f - Mathf.Exp(-m_reachSpeed * Time.deltaTime); // Same speed at any FPS
            for (int i = 0; i < m_reach.Length; i++) m_reach[i] = Mathf.Lerp(m_reach[i], m_cone.RayLengths[i], k); // Smooth shape
            Color target = m_alarm && m_alarm.IsRinging ? m_seenColor : m_calmColor; // Does it see her?
            m_color = Color.Lerp(m_color, target, 1f - Mathf.Exp(-m_colorSpeed * Time.deltaTime)); // Smooth color
            Draw(); // Shape
            m_block.SetColor(s_baseColor, m_color); // Color
            m_renderer.SetPropertyBlock(m_block); // Apply
        }

        // Creates the mesh: a grid of rays and rings on the floor, and a fan from the lens.
        void Build(int rays)
        {
            var go = new GameObject("Luz de la camara"); // World space: the camera turns, the mesh does not
            m_mesh = new Mesh { name = "Luz de la camara" }; m_mesh.MarkDynamic(); // Changes every frame
            go.AddComponent<MeshFilter>().sharedMesh = m_mesh; // Shape
            m_renderer = go.AddComponent<MeshRenderer>(); // Look
            m_renderer.sharedMaterial = m_material; // Soft light
            m_renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // Light casts no shadow
            m_renderer.receiveShadows = false; // Nor receives it
            m_renderer.sortingOrder = -50; // Under every drawing

            m_reach = new float[rays]; System.Array.Copy(m_cone.RayLengths, m_reach, rays); // Start with the real shape
            int floor = rays * k_rings, total = floor + rays + 1; // Floor points, then the end of each lens ray, then the lens
            m_points = new Vector3[total]; m_border = new Vector3[total]; m_colors = new Color[total]; // Buffers
            var tris = new int[(rays - 1) * (k_rings - 1) * 6 + (m_lensLight ? (rays - 1) * 3 : 0)]; int t = 0; // Triangles
            for (int i = 0; i < rays - 1; i++)
            {
                for (int r = 0; r < k_rings - 1; r++) // Floor
                {
                    int a = i * k_rings + r, b = a + 1, c = a + k_rings, d = c + 1; // One square
                    tris[t++] = a; tris[t++] = b; tris[t++] = d; tris[t++] = a; tris[t++] = d; tris[t++] = c;
                }
                if (m_lensLight) { tris[t++] = total - 1; tris[t++] = floor + i; tris[t++] = floor + i + 1; } // Lens
            }
            for (int i = 0; i < floor; i++) m_colors[i] = Color.white; // Floor: full strength
            for (int i = floor; i < total - 1; i++) { m_colors[i] = Color.clear; m_border[i] = new Vector3(10f, 10f, 4f); } // Lens rays fade out on the floor
            m_colors[total - 1] = new Color(1f, 1f, 1f, m_lensStrength); m_border[total - 1] = new Vector3(10f, 10f, 4f); // Strong at the lens
            m_mesh.vertices = m_points; m_mesh.colors = m_colors; m_mesh.triangles = tris; // First shape
        }

        // Places every point of the light.
        void Draw()
        {
            int rays = m_reach.Length, floor = rays * k_rings; // Sizes
            Vector3 origin = new Vector3(transform.position.x, m_cone.FloorHeight + 0.03f, transform.position.z); // On the floor, below the camera
            Vector3 forward = transform.forward; forward.y = 0f; forward.Normalize(); // Where it looks
            float half = m_cone.ViewAngle * 0.5f; // Half of the view
            for (int i = 0; i < rays; i++)
            {
                float angle = Mathf.Lerp(-half, half, i / (float)(rays - 1)); // Ray
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * forward; // Its direction
                float side = Mathf.Sin((half - Mathf.Abs(angle)) * Mathf.Deg2Rad); // Meters to the side, per meter
                for (int r = 0; r < k_rings; r++)
                {
                    float d = m_reach[i] * r / (k_rings - 1); // Meters from the camera
                    int p = i * k_rings + r; // Point
                    m_points[p] = origin + dir * d; // Where
                    m_border[p] = new Vector3(d * side, m_reach[i] - d, d); // How far from the border
                }
                m_points[floor + i] = origin + dir * (m_reach[i] * 0.7f); // End of the lens ray
            }
            m_points[m_points.Length - 1] = m_lens.position; // Lens
            m_mesh.vertices = m_points; m_mesh.SetUVs(0, m_border); m_mesh.RecalculateBounds(); // Apply
        }

        // Exclamation mark over the camera while it calls the guards.
        void UpdateSign(bool show)
        {
            if (!show) { m_signTime = -1f; if (m_sign && m_sign.gameObject.activeSelf) m_sign.gameObject.SetActive(false); return; } // Hidden
            if (!m_sign) BuildSign(); // First time
            if (!m_sign.gameObject.activeSelf) m_sign.gameObject.SetActive(true); // Shown
            m_signTime = m_signTime < 0f ? 0f : m_signTime + Time.deltaTime; // Time on screen
            if (!m_cam) m_cam = Camera.main; // Find it once
            float pop = Mathf.Clamp01(m_signTime / 0.3f); // 0..1 in 0.3 s
            float scale = pop < 0.6f ? Mathf.Lerp(0f, 1.35f, pop / 0.6f) : Mathf.Lerp(1.35f, 1f, (pop - 0.6f) / 0.4f); // Pops in
            scale *= 1f + 0.08f * Mathf.Sin(Time.time * 12f); // Nervous
            m_sign.transform.localScale = Vector3.one * scale; // Size
            m_sign.transform.position = transform.position + Vector3.up * m_signHeight; // Over the camera
            if (m_cam) m_sign.transform.rotation = m_cam.transform.rotation; // Facing the player
        }

        // Creates the exclamation mark with the font of the other texts.
        void BuildSign()
        {
            var go = new GameObject("Aviso de la camara"); // World space
            m_sign = go.AddComponent<TextMeshPro>(); // Text
            var popups = FeelPopups.Instance; // Font of the game
            if (popups && popups.Font) m_sign.font = popups.Font; // Same look
            m_sign.text = "!"; m_sign.fontSize = 12f; m_sign.color = m_signColor; // Big and red
            m_sign.alignment = TextAlignmentOptions.Center; m_sign.textWrappingMode = TextWrappingModes.NoWrap; // Centered
            m_sign.rectTransform.sizeDelta = new Vector2(2f, 2f); // Room
            UIJuice.Outline(m_sign, 0.22f, new Color32(26, 20, 34, 255)); // Dark ink
            m_sign.sortingOrder = 50; // Above the drawings
        }
    }
}
