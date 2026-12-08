using UnityEngine; // MonoBehaviour, SpriteRenderer, MeshRenderer

namespace LastFrame.GameFeel // Game feel (Feel) of Last Frame
{
    /// <summary>
    /// Makes a weapon on the floor call the player (08/12: the corrector and the pen looked like stickers, flat and with a black border).
    /// The drawing swings from side to side and hops every now and then with a glint, a shadow under it shows that it floats,
    /// and a colored outline with soft rays replaces the black border. Gold stays only for the memory tape (PickupBeacon).
    /// </summary>
    public class WeaponBeacon : MonoBehaviour // Eye-catching weapon
    {
        [Header("Movement")]
        [SerializeField] float m_swingAngle = 35f; // Degrees to each side
        [SerializeField] float m_swingSpeed = 1.8f; // How fast it swings
        [SerializeField] float m_hopEvery = 2.2f; // Seconds between hops (more than 1.2)
        [SerializeField] float m_hopHeight = 0.38f; // Meters
        [SerializeField, Range(0f, 0.4f)] float m_squash = 0.16f; // How much it squashes before and after

        [Header("Light")]
        [SerializeField, ColorUsage(false, true)] Color m_color = new Color(0.35f, 0.95f, 1.1f); // Light blue
        [SerializeField, Range(0f, 1f)] float m_outlineAlpha = 0.9f; // Outline
        [SerializeField, Range(0f, 1f)] float m_raysAlpha = 0.3f; // Soft: the movement is the star
        [SerializeField] float m_raysSize = 2.2f; // Meters
        [SerializeField, Range(0f, 1f)] float m_shadowAlpha = 0.9f; // Shadow on the floor
        [SerializeField] float m_shadowSize = 1.25f; // Meters

        [Header("Materials")]
        [SerializeField] Material m_outlineMaterial; // LastFrame/FX/Outline
        [SerializeField] Material m_raysMaterial; // LastFrame/FX/Additive
        [SerializeField] Material m_starMaterial; // LastFrame/FX/Additive

        const float k_expand = 1.4f; // Outline quad bigger than the drawing
        const int k_raysQueue = 2455; // After the set, behind the drawing
        static readonly int s_baseColor = Shader.PropertyToID("_BaseColor"), s_baseMap = Shader.PropertyToID("_BaseMap"), s_expand = Shader.PropertyToID("_Expand"), s_aspect = Shader.PropertyToID("_Aspect"); // Shader values
        static Mesh s_quad; // Shared
        static Sprite s_shadow; // Round soft drawing made by code

        Transform m_visual; // Part that floats (Collectible)
        SpriteRenderer m_drawing; // The weapon
        Vector3 m_restPos, m_restScale; // Drawing at rest
        float m_visualRest; // Height of the floating part at rest
        MeshRenderer m_outline, m_rays, m_star; // Light
        SpriteRenderer m_shadow; // On the floor
        Material m_raysBehind; // Copy of the rays material drawn before the drawing
        MaterialPropertyBlock m_block; // Colors without new materials
        float m_phase; // Random start
        Camera m_cam; // To face it

        // Finds the drawing and builds the light and the shadow.
        void Start()
        {
            m_visual = transform.Find("Visual"); // Floating part
            var drawing = transform.Find("Visual/Sprite"); // Weapon
            if (drawing) m_drawing = drawing.GetComponent<SpriteRenderer>(); // Its drawing
            if (!m_drawing || !m_drawing.sprite) { enabled = false; return; } // Nothing to show
            var border = transform.Find("Visual/Outline"); // Old black border
            if (border) border.gameObject.SetActive(false); // Looked like a sticker

            m_restPos = drawing.localPosition; m_restScale = drawing.localScale; // At rest
            m_visualRest = m_visual.localPosition.y; // At rest
            m_block = new MaterialPropertyBlock(); // Reused
            m_phase = Random.value * 5f; // Desync
            if (m_raysMaterial) m_raysBehind = new Material(m_raysMaterial) { renderQueue = k_raysQueue }; // Behind
            m_rays = NewQuad("Rayos", m_raysBehind, transform); // Turn slowly
            m_star = NewQuad("Destello", m_starMaterial, transform); // Glint
            BuildOutline(); // Colored border
            BuildShadow(); // Floor
        }

        // Frees the material copy.
        void OnDestroy()
        {
            if (m_raysBehind) Destroy(m_raysBehind); // No leak
        }

        // Outline quad, child of the drawing so it moves with it.
        void BuildOutline()
        {
            m_outline = NewQuad("Contorno", m_outlineMaterial, m_drawing.transform); // Behind the drawing
            if (!m_outline) return; // Missing material
            Vector2 size = m_drawing.sprite.bounds.size; // Size of the drawing
            m_outline.transform.localPosition = m_drawing.sprite.bounds.center + Vector3.forward * 0.02f; // Just behind
            m_outline.transform.localScale = new Vector3(size.x * k_expand, size.y * k_expand, 1f); // A bit bigger
            Color c = m_color; c.a = m_outlineAlpha; // Color
            m_block.SetTexture(s_baseMap, m_drawing.sprite.texture); // Same shape
            m_block.SetColor(s_baseColor, c); // Color
            m_block.SetFloat(s_expand, k_expand); // Bigger quad
            m_block.SetFloat(s_aspect, size.x / size.y); // Same width all around
            m_outline.SetPropertyBlock(m_block); // Apply
            m_block.Clear(); // For the others
        }

        // Round shadow lying on the floor.
        void BuildShadow()
        {
            if (!s_shadow) // Made once
            {
                const int n = 64; // Pixels
                var texture = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave }; // Soft dot
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude / (n / 2f); // 0 center, 1 edge
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.35f, 1f, d)))); // Fades out
                }
                texture.Apply(); // Ready
                s_shadow = Sprite.Create(texture, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n); // One meter wide
                s_shadow.hideFlags = HideFlags.HideAndDontSave; // Never saved
            }
            var go = new GameObject("Sombra"); // Holder
            go.transform.SetParent(transform, false); // Goes away with the pickup
            go.transform.localPosition = Vector3.up * 0.05f; // Over the floor
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // Lying down
            m_shadow = go.AddComponent<SpriteRenderer>(); // Look
            m_shadow.sprite = s_shadow; // Dot
            m_shadow.sharedMaterial = m_drawing.sharedMaterial; // Same as the weapon
            m_shadow.sortingOrder = -1; // Under everything
        }

        // One quad with a material (null if it is missing).
        static MeshRenderer NewQuad(string name, Material material, Transform parent)
        {
            if (!material) return null; // Not assigned
            if (!s_quad) s_quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx"); // Unity's quad
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); // Empty quad
            go.transform.SetParent(parent, false); // Goes away with the pickup
            go.GetComponent<MeshFilter>().sharedMesh = s_quad; // Shape
            var renderer = go.GetComponent<MeshRenderer>(); // Look
            renderer.sharedMaterial = material; // Light
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // Light casts no shadow
            renderer.receiveShadows = false; // Nor receives it
            return renderer; // Ready
        }

        // Animates everything (real time: it also moves during the camera shots).
        void LateUpdate()
        {
            if (!m_cam) m_cam = Camera.main; // Find it once
            if (!m_cam) return; // Not yet
            float t = Time.unscaledTime + m_phase; // Clock
            Hop(Mathf.Repeat(t, Mathf.Max(1.2f, m_hopEvery)), out float height, out float tall, out float glint); // Where the hop is

            var drawing = m_drawing.transform; // The weapon
            float wide = 1f + (1f - tall) * 0.8f; // Squashed = wider
            float halfHeight = m_drawing.sprite.bounds.extents.y * m_restScale.y; // To squash against the floor, not the middle
            drawing.localScale = new Vector3(m_restScale.x * wide, m_restScale.y * tall, m_restScale.z); // Squash and stretch
            drawing.localPosition = m_restPos + Vector3.up * (height - (1f - tall) * halfHeight); // Hop
            drawing.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * m_swingSpeed) * m_swingAngle, Mathf.Sin(t * m_swingSpeed + 0.8f) * 5f); // Swing

            Quaternion face = m_cam.transform.rotation; // Facing the camera
            Vector3 center = m_visual.TransformPoint(m_restPos + Vector3.up * height); // Middle of the weapon
            Put(m_rays, center, face * Quaternion.Euler(0f, 0f, t * 18f), m_raysSize, m_raysAlpha); // Rays
            Put(m_star, center - m_cam.transform.forward * 0.6f + face * new Vector3(0.35f, 0.3f), face * Quaternion.Euler(0f, 0f, glint * 45f), 0.9f * glint, glint); // Glint

            float up = Mathf.Clamp01((height + m_visual.localPosition.y - m_visualRest + 0.15f) / 0.6f); // 0 low, 1 high
            m_shadow.transform.localScale = new Vector3(1f, 0.6f, 1f) * (m_shadowSize * Mathf.Lerp(1.1f, 0.65f, up)); // Smaller when it goes up
            m_shadow.color = new Color(0.05f, 0.03f, 0.08f, m_shadowAlpha * Mathf.Lerp(1f, 0.55f, up)); // And lighter
        }

        // One hop: gets ready, jumps, lands and bounces once. Gives the height (meters), how tall the drawing is (1 = normal) and the glint (0..1).
        void Hop(float time, out float height, out float tall, out float glint)
        {
            height = 0f; tall = 1f; glint = 0f; // At rest
            if (time < 0.18f) tall = 1f - m_squash * Mathf.Sin(time / 0.18f * Mathf.PI * 0.5f); // Gets ready
            else if (time < 0.62f) // Jumps
            {
                float k = (time - 0.18f) / 0.44f; // 0..1
                height = m_hopHeight * 4f * k * (1f - k); // Up and down
                tall = k < 0.2f ? Mathf.Lerp(1f - m_squash, 1f + m_squash * 0.8f, k / 0.2f) : Mathf.Lerp(1f + m_squash * 0.8f, 1f, (k - 0.2f) / 0.8f); // Stretches
                glint = Mathf.Sin(k * Mathf.PI); // Shines at the top
            }
            else if (time < 0.8f) tall = 1f - m_squash * Mathf.Sin((time - 0.62f) / 0.18f * Mathf.PI); // Lands
            else if (time < 1.1f) height = m_hopHeight * 0.18f * Mathf.Sin((time - 0.8f) / 0.3f * Mathf.PI); // Bounces
        }

        // Places one quad and sets its light.
        void Put(MeshRenderer quad, Vector3 position, Quaternion rotation, float size, float alpha)
        {
            if (!quad) return; // Missing material
            quad.transform.SetPositionAndRotation(position, rotation); // Where
            quad.transform.localScale = Vector3.one * size; // Size
            Color c = m_color; c.a = alpha; // How visible
            m_block.SetColor(s_baseColor, c); // Color
            quad.SetPropertyBlock(m_block); // Apply
        }
    }
}
