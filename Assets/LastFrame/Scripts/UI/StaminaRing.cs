using UnityEngine; // MonoBehaviour
using UnityEngine.UI; // Image

namespace LastFrame.UI // UI of Last Frame
{
    /// <summary>
    /// 10/12: run stamina as a ring around the stealth eye (Daniel: the eye keeps its size, the ring goes outside).
    /// It empties while Ollie runs and fills while she walks; it only shows while it is not full; red when she is out of breath.
    /// Lives on an editable RectTransform inside PF_Ollie (falls back to spawning behind the eye at runtime if missing).
    /// </summary>
    public class StaminaRing : MonoBehaviour // Ring around the eye
    {
        static readonly Color k_track = new Color(0.08f, 0.06f, 0.06f, 0.45f); // Empty part
        static readonly Color k_full = new Color(0.95f, 0.86f, 0.58f); // Brass, like the eye
        static readonly Color k_low = new Color(0.98f, 0.6f, 0.25f); // Almost empty
        static readonly Color k_tired = new Color(0.86f, 0.3f, 0.27f); // Out of breath
        const float k_size = 1.15f; // Ring diameter / drawn eye size
        const float k_outerRadius = 1f; // Outer radius in -1..1 units
        const float k_innerRadius = 0.74f; // Inner radius in -1..1 units
        static Sprite s_ring; // Shared ring picture

        [Tooltip("Draw a ring guide in the Scene View while in Edit Mode.")]
        [SerializeField] bool m_showEditGizmo = true; // Scene View guide toggle
        [Tooltip("Keep the ring visible even when stamina is full (useful while adjusting in Play Mode).")]
        [SerializeField] bool m_previewAlwaysVisible; // Always-show preview toggle

        LastFrame.Player.PlayerMovement m_player; Image m_track, m_fill; CanvasGroup m_group; float m_alpha; // State

        // Forgets the picture (domain reload off).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_ring = null; } // Clear cached sprite

        // Initializes a standalone ring placed manually on another Canvas.
        void Start()
        {
            if (m_fill == null && GetComponent<StealthIndicator>() == null) Init(null, null); // Fallback self-init
        }

        // Builds the ring images, preserving an editable RectTransform when mounted on its own object.
        public void Init(Image eye, Material onTop)
        {
            if (m_fill != null) return; // Already built

            m_player = GetComponentInParent<LastFrame.Player.PlayerMovement>(); // Ollie on parent
            if (!m_player && eye) m_player = eye.GetComponentInParent<LastFrame.Player.PlayerMovement>(); // Ollie via eye
            if (!m_player) m_player = FindAnyObjectByType<LastFrame.Player.PlayerMovement>(); // Ollie in scene
            if (!m_player) { enabled = false; return; } // Nothing to show

            RectTransform root; // Ring holder
            bool isStandaloneEditable = GetComponent<StealthIndicator>() == null && transform is RectTransform; // Placed manually in Edit Mode
            if (isStandaloneEditable)
            {
                root = (RectTransform)transform; // Keep Edit Mode rect, size and order
                m_group = root.GetComponent<CanvasGroup>(); // Existing canvas group
                if (!m_group) m_group = root.gameObject.AddComponent<CanvasGroup>(); // Add if missing
            }
            else
            {
                if (!eye) { enabled = false; return; } // Fallback needs eye reference
                root = new GameObject("Anillo de resistencia", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>(); // Holder
                root.SetParent(eye.rectTransform.parent, false); root.SetSiblingIndex(eye.rectTransform.GetSiblingIndex()); // Behind the eye
                root.anchorMin = eye.rectTransform.anchorMin; root.anchorMax = eye.rectTransform.anchorMax; root.pivot = new Vector2(0.5f, 0.5f); // Same anchors
                Vector2 size = eye.rectTransform.rect.size; float d = (eye.preserveAspect ? Mathf.Min(size.x, size.y) : Mathf.Max(size.x, size.y)) * k_size; // Circle around the drawn eye
                Vector2 eyeCenter = eye.rectTransform.anchoredPosition + Vector2.Scale(new Vector2(0.5f, 0.5f) - eye.rectTransform.pivot, size); // Eye middle
                root.anchoredPosition = eyeCenter; root.sizeDelta = new Vector2(d, d); root.localScale = Vector3.one; // Around the eye
                m_group = root.GetComponent<CanvasGroup>(); // Holder canvas group
            }

            var canvas = root.GetComponentInParent<Canvas>(); // Parent canvas
            Material ringMaterial = canvas != null && canvas.renderMode == RenderMode.WorldSpace ? onTop : null; // Always-on-top only in World Space

            m_alpha = m_previewAlwaysVisible ? 1f : 0f; // Initial visibility
            m_group.alpha = m_alpha; m_group.blocksRaycasts = false; m_group.interactable = false; // Hidden while full
            m_track = NewImage(root, "Fondo", ringMaterial); m_track.color = k_track; // Empty part
            m_fill = NewImage(root, "Relleno", ringMaterial); m_fill.type = Image.Type.Filled; m_fill.fillMethod = Image.FillMethod.Radial360; // Fills around
            m_fill.fillOrigin = (int)Image.Origin360.Top; m_fill.fillClockwise = false; // Empties clockwise from the top
        }

        // One stretched image with the ring picture.
        static Image NewImage(RectTransform parent, string name, Material material)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>(); // UI image
            var rt = image.rectTransform; rt.SetParent(parent, false); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; // Fills the holder
            image.sprite = Ring(); image.raycastTarget = false; if (material) image.material = material; // Look, never hidden in props
            return image; // Created image
        }

        // Follows Ollie's stamina.
        void LateUpdate()
        {
            if (!m_player || !m_fill) return; // Not built
            float s = m_player.Stamina01; // 0..1
            m_fill.fillAmount = s; // How much is left
            m_fill.color = m_player.IsTired ? k_tired : s < 0.3f ? k_low : k_full; // Colour per state
            float target = m_previewAlwaysVisible || s < 0.999f || m_player.IsTired ? 1f : 0f; // Only while not full
            m_alpha = Mathf.MoveTowards(m_alpha, target, Time.unscaledDeltaTime * (target > m_alpha ? 8f : 2.5f)); // Quick in, slow out
            m_group.alpha = m_alpha; // Apply
        }

        // A smooth ring drawn by code (white: tinted by the images).
        static Sprite Ring()
        {
            if (s_ring) return s_ring; // Already made
            const int n = 128; // Pixels
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave }; // Never saved
            float px = 2f / n; // One pixel in -1..1 units
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) // Every pixel
            {
                float r = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f).magnitude; // Distance from the middle
                float a = Mathf.Clamp01((k_outerRadius - r) / px) * Mathf.Clamp01((r - k_innerRadius) / px); // Soft edges
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, a)); // White ring
            }
            texture.Apply(); // Ready
            s_ring = Sprite.Create(texture, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f); // Any size
            s_ring.hideFlags = HideFlags.HideAndDontSave; // Never saved
            return s_ring; // Shared sprite
        }

#if UNITY_EDITOR
        // Draws a soft brass ring guide in Edit Mode.
        void OnDrawGizmos()
        {
            if (Application.isPlaying || !m_showEditGizmo) return; // Edit Mode only
            DrawRingGizmo(new Color(k_full.r, k_full.g, k_full.b, 0.7f)); // Semi-transparent brass
        }

        // Draws a full-bright ring guide when selected in Edit Mode.
        void OnDrawGizmosSelected()
        {
            if (Application.isPlaying || !m_showEditGizmo) return; // Edit Mode only
            DrawRingGizmo(k_full); // Full brass
        }

        // Draws outer and inner ring outlines matching the RectTransform bounds.
        void DrawRingGizmo(Color color)
        {
            if (GetComponent<StealthIndicator>() != null) return; // Only standalone rings
            if (!(transform is RectTransform rt)) return; // Needs RectTransform

            Rect rect = rt.rect; // Local bounds
            Vector2 center = rect.center; // Local center
            Vector2 half = rect.size * 0.5f; // Half extents
            if (half.x <= 0.0001f || half.y <= 0.0001f) return; // Too small to draw

            Matrix4x4 prevMatrix = Gizmos.matrix; // Save matrix
            Color prevColor = Gizmos.color; // Save colour
            Gizmos.matrix = rt.localToWorldMatrix; // Transform into world space
            Gizmos.color = color; // Set guide colour

            DrawEllipse(center, half * k_outerRadius, 48); // Outer edge
            DrawEllipse(center, half * k_innerRadius, 48); // Inner edge

            Gizmos.matrix = prevMatrix; // Restore matrix
            Gizmos.color = prevColor; // Restore colour
        }

        // Draws a 2D ellipse in local XY space.
        static void DrawEllipse(Vector2 center, Vector2 radii, int segments)
        {
            float step = Mathf.PI * 2f / segments; // Radians per segment
            Vector3 prev = new Vector3(center.x + radii.x, center.y, 0f); // Starting point
            for (int i = 1; i <= segments; i++) // Walk around full circle
            {
                float angle = step * i; // Current angle
                Vector3 next = new Vector3(center.x + Mathf.Cos(angle) * radii.x, center.y + Mathf.Sin(angle) * radii.y, 0f); // Next point
                Gizmos.DrawLine(prev, next); // Draw segment
                prev = next; // Advance
            }
        }
#endif
    }
}
