using UnityEngine; // MonoBehaviour
using UnityEngine.UI; // Image

namespace LastFrame.UI // UI of Last Frame
{
    /// <summary>
    /// 10/12: run stamina as a ring around the stealth eye (Daniel: the eye keeps its size, the ring goes outside).
    /// It empties while Ollie runs and fills while she walks; it only shows while it is not full; red when she is out of breath.
    /// StealthIndicator adds it at runtime, so the HUD prefab is not touched.
    /// </summary>
    public class StaminaRing : MonoBehaviour // Ring around the eye
    {
        static readonly Color k_track = new Color(0.08f, 0.06f, 0.06f, 0.45f); // Empty part
        static readonly Color k_full = new Color(0.95f, 0.86f, 0.58f); // Brass, like the eye
        static readonly Color k_low = new Color(0.98f, 0.6f, 0.25f); // Almost empty
        static readonly Color k_tired = new Color(0.86f, 0.3f, 0.27f); // Out of breath
        const float k_size = 1.15f; // Ring diameter / drawn eye size
        static Sprite s_ring; // Shared ring picture

        LastFrame.Player.PlayerMovement m_player; Image m_track, m_fill; CanvasGroup m_group; float m_alpha; // State

        // Forgets the picture (domain reload off).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_ring = null; }

        /// <summary>Builds the ring behind the eye icon, with the same always-on-top material.</summary>
        public void Init(Image eye, Material onTop)
        {
            m_player = GetComponentInParent<LastFrame.Player.PlayerMovement>(); // Ollie
            if (!eye || !m_player) { enabled = false; return; } // Nothing to show
            var root = new GameObject("Anillo de resistencia", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>(); // Holder
            root.SetParent(eye.rectTransform.parent, false); root.SetSiblingIndex(eye.rectTransform.GetSiblingIndex()); // Behind the eye
            root.anchorMin = eye.rectTransform.anchorMin; root.anchorMax = eye.rectTransform.anchorMax; root.pivot = new Vector2(0.5f, 0.5f); // Same anchors
            Vector2 size = eye.rectTransform.rect.size; float d = (eye.preserveAspect ? Mathf.Min(size.x, size.y) : Mathf.Max(size.x, size.y)) * k_size; // Circle around the drawn eye (the rect is wider than the square sprite)
            Vector2 eyeCenter = eye.rectTransform.anchoredPosition + Vector2.Scale(new Vector2(0.5f, 0.5f) - eye.rectTransform.pivot, size); // Eye middle
            root.anchoredPosition = eyeCenter; root.sizeDelta = new Vector2(d, d); root.localScale = Vector3.one; // Around the eye
            m_group = root.GetComponent<CanvasGroup>(); m_group.alpha = 0f; m_group.blocksRaycasts = false; m_group.interactable = false; // Hidden while full
            m_track = NewImage(root, "Fondo", onTop); m_track.color = k_track; // Empty part
            m_fill = NewImage(root, "Relleno", onTop); m_fill.type = Image.Type.Filled; m_fill.fillMethod = Image.FillMethod.Radial360; // Fills around
            m_fill.fillOrigin = (int)Image.Origin360.Top; m_fill.fillClockwise = false; // Empties clockwise from the top
        }

        // One stretched image with the ring picture.
        static Image NewImage(RectTransform parent, string name, Material material)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>(); // UI image
            var rt = image.rectTransform; rt.SetParent(parent, false); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; // Fills the holder
            image.sprite = Ring(); image.raycastTarget = false; if (material) image.material = material; // Look, never hidden in props
            return image;
        }

        // Follows Ollie's stamina.
        void LateUpdate()
        {
            if (!m_player || !m_fill) return; // Not built
            float s = m_player.Stamina01; // 0..1
            m_fill.fillAmount = s; // How much is left
            m_fill.color = m_player.IsTired ? k_tired : s < 0.3f ? k_low : k_full; // Colour per state
            float target = s < 0.999f || m_player.IsTired ? 1f : 0f; // Only while not full
            m_alpha = Mathf.MoveTowards(m_alpha, target, Time.unscaledDeltaTime * (target > m_alpha ? 8f : 2.5f)); // Quick in, slow out
            m_group.alpha = m_alpha; // Apply
        }

        // A smooth ring drawn by code (white: tinted by the images).
        static Sprite Ring()
        {
            if (s_ring) return s_ring; // Already made
            const int n = 128; const float outer = 1f, inner = 0.74f; // Pixels, radii (0..1)
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave }; // Never saved
            float px = 2f / n; // One pixel in -1..1 units
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float r = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f).magnitude; // Distance from the middle
                float a = Mathf.Clamp01((outer - r) / px) * Mathf.Clamp01((r - inner) / px); // Soft edges
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, a)); // White ring
            }
            texture.Apply(); // Ready
            s_ring = Sprite.Create(texture, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f); // Any size
            s_ring.hideFlags = HideFlags.HideAndDontSave; // Never saved
            return s_ring;
        }
    }
}
