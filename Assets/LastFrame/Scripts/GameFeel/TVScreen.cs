using UnityEngine; // MonoBehaviour

namespace LastFrame.GameFeel // Game feel (Feel) of Last Frame
{
    /// <summary>
    /// Cartoons playing on the old TV of set 1 (05/12): a small glowing picture on the front of the screen mesh,
    /// drawn in code (sky, sun, a bouncing ball and a little character that hops), plus a flicker on the TV glow light.
    /// The screen mesh and the light stay as they were; this only adds a child quad.
    /// </summary>
    public class TVScreen : MonoBehaviour // Animated TV picture
    {
        [SerializeField] Renderer m_screen; // Screen mesh (empty = child named "Screen")
        [SerializeField] Light m_glow; // Room light of the TV (empty = object named "Brillo de la tele")
        [SerializeField] float m_fps = 10f; // Cartoon frame rate
        [SerializeField, Range(0.5f, 1f)] float m_fill = 0.82f; // Size of the picture on the screen face

        const int W = 64, H = 48; // Picture pixels (chunky on purpose)
        Texture2D m_tex; Color32[] m_px; Material m_mat; // Picture
        float m_next; int m_frame; float m_baseIntensity; // Timing

        static readonly Color32[] k_skies = { new Color32(120, 200, 255, 255), new Color32(255, 170, 210, 255), new Color32(170, 255, 190, 255), new Color32(255, 220, 120, 255) };

        void Start()
        {
            if (!m_screen) { var s = transform.Find("Screen"); if (s) m_screen = s.GetComponent<Renderer>(); }
            if (!m_glow) { var g = GameObject.Find("Brillo de la tele"); if (g) m_glow = g.GetComponent<Light>(); }
            if (m_glow) m_baseIntensity = m_glow.intensity;
            if (!m_screen) { enabled = false; return; }

            m_tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            m_px = new Color32[W * H];
            var shader = Shader.Find("Universal Render Pipeline/Unlit"); if (!shader) shader = Shader.Find("Unlit/Texture");
            m_mat = new Material(shader); m_mat.mainTexture = m_tex; if (m_mat.HasProperty("_BaseMap")) m_mat.SetTexture("_BaseMap", m_tex);

            // Quad on the front face of the screen mesh (its local +Z, where the guard looks from).
            var mf = m_screen.GetComponent<MeshFilter>();
            Bounds b = mf && mf.sharedMesh ? mf.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.one);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Dibujos (pantalla)";
            Destroy(quad.GetComponent<Collider>()); // Only a picture
            quad.transform.SetParent(m_screen.transform, false);
            // Outer face = the side of the screen away from the TV body (the screen sits on one face of the cabinet).
            float side = m_screen.transform.InverseTransformPoint(transform.position).z > b.center.z ? -1f : 1f;
            quad.transform.localPosition = b.center + new Vector3(0f, 0f, side * (b.extents.z + 0.05f));
            quad.transform.localRotation = side > 0f ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity; // Visible side faces out
            quad.transform.localScale = new Vector3(b.size.x * m_fill, b.size.y * m_fill, 1f);
            var r = quad.GetComponent<MeshRenderer>(); r.sharedMaterial = m_mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Draw();
        }

        void Update()
        {
            if (Time.time < m_next) return;
            m_next = Time.time + 1f / m_fps; m_frame++;
            Draw();
        }

        void Draw()
        {
            int scene = (m_frame / 40) % k_skies.Length; // New "episode" every 4 s
            Color32 sky = k_skies[scene];
            Color32 ground = new Color32(90, 190, 90, 255);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    m_px[y * W + x] = y < 12 ? ground : sky;

            Circle(52, 38, 5, new Color32(255, 230, 60, 255)); // Sun
            int bx = (m_frame * 2) % (W + 10) - 5; // Ball rolls across
            int by = 13 + Mathf.RoundToInt(Mathf.Abs(Mathf.Sin(m_frame * 0.45f)) * 18f); // and bounces
            Circle(bx, by, 4, new Color32(240, 60, 60, 255));
            int hop = (m_frame % 6) < 3 ? 2 : 0; // Character hops
            Rect(18, 12 + hop, 7, 10, new Color32(40, 40, 60, 255)); // Body
            Circle(21, 25 + hop, 4, new Color32(255, 255, 255, 255)); // Head
            Set(20, 26 + hop, new Color32(0, 0, 0, 255)); Set(23, 26 + hop, new Color32(0, 0, 0, 255)); // Eyes
            if ((m_frame % 23) == 0) for (int i = 0; i < m_px.Length; i++) m_px[i] = new Color32(255, 255, 255, 255); // Cut flash

            for (int y = 0; y < H; y += 3) for (int x = 0; x < W; x++) { var c = m_px[y * W + x]; m_px[y * W + x] = new Color32((byte)(c.r * 0.85f), (byte)(c.g * 0.85f), (byte)(c.b * 0.85f), 255); } // Scanlines
            m_tex.SetPixels32(m_px); m_tex.Apply(false);

            if (m_glow) { m_glow.color = Color.Lerp(Color.white, sky, 0.6f); m_glow.intensity = m_baseIntensity * Random.Range(0.75f, 1.15f); } // Flicker
        }

        void Set(int x, int y, Color32 c) { if (x >= 0 && x < W && y >= 0 && y < H) m_px[y * W + x] = c; }
        void Rect(int x0, int y0, int w, int h, Color32 c) { for (int y = y0; y < y0 + h; y++) for (int x = x0; x < x0 + w; x++) Set(x, y, c); }
        void Circle(int cx, int cy, int r, Color32 c) { for (int y = -r; y <= r; y++) for (int x = -r; x <= r; x++) if (x * x + y * y <= r * r) Set(cx + x, cy + y, c); }

        void OnDestroy() { if (m_tex) Destroy(m_tex); if (m_mat) Destroy(m_mat); }
    }
}
