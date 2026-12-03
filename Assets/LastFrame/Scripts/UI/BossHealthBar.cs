using LastFrame.Enemies; // BossReplacement
using TMPro; // TextMeshProUGUI
using UnityEngine; // MonoBehaviour, RectTransform
using UnityEngine.UI; // Canvas, Image, CanvasScaler

namespace LastFrame.UI // UI scripts of Last Frame
{
    /// <summary>
    /// The Replacement's health bar (GDD: in set 5 the HUD shows the boss health bar; design by Laura).
    /// Placeholder built at runtime at the top of the screen; it only listens to the boss events, so Laura's final bar
    /// can replace it without touching the boss (dependency inversion).
    /// </summary>
    public class BossHealthBar : MonoBehaviour // Boss bar (placeholder)
    {
        [SerializeField] BossReplacement m_boss; // Empty = the first boss in the scene
        [SerializeField] string m_title = "EL REEMPLAZO"; // Name above the bar
        [SerializeField] Color m_fillColor = new Color(0.55f, 0.85f, 1f); // Bright "vector" blue (the copy is perfect and shiny)
        [SerializeField] Color m_backColor = new Color(0.05f, 0.05f, 0.08f, 0.85f); // Ink black
        [SerializeField] Color m_textColor = new Color(0.95f, 0.93f, 0.88f); // Paper white
        [SerializeField] float m_fillSpeed = 3f; // How fast the bar catches up (a short drain feels better)
        [SerializeField] int m_sortingOrder = 50; // Above the HUD, below the game over

        RectTransform m_fill; // Bar fill (scaled on X)
        TextMeshProUGUI m_label; // Title + phase
        GameObject m_root; // Whole bar
        float m_shown = 1f; // Displayed fraction (animated)
        float m_target = 1f; // Real fraction

        // Finds the boss and builds the bar.

        void Start()
        {
            var officialHUD = FindFirstObjectByType<BossHealthHUD>();

            if (officialHUD && officialHUD.isActiveAndEnabled)
            {
                enabled = false;
                return;
            }

            if (!m_boss)
                m_boss = FindFirstObjectByType<BossReplacement>();

            if (!m_boss)
            {
                enabled = false;
                return;
            }

            Build();

            m_boss.OnHealthChanged += HandleHealth;
            m_boss.OnPhaseChanged += HandlePhase;
            m_boss.OnDefeated += HandleDefeated;

            HandleHealth(m_boss.Health, m_boss.MaxHealth);
            HandlePhase(m_boss.PhaseIndex);

            m_shown = m_target;
        }


        // Stops listening.
        void OnDestroy()
        {
            if (!m_boss) return; // Nothing hooked
            m_boss.OnHealthChanged -= HandleHealth; // Unhook
            m_boss.OnPhaseChanged -= HandlePhase; // Unhook
            m_boss.OnDefeated -= HandleDefeated; // Unhook
        }

        // Animates the fill toward the real value.
        void Update()
        {
            if (!m_fill) return; // Not built
            m_shown = Mathf.MoveTowards(m_shown, m_target, m_fillSpeed * Time.deltaTime); // Drain
            m_fill.localScale = new Vector3(m_shown, 1f, 1f); // Apply
        }

        // New health value.
        void HandleHealth(int current, int max) => m_target = max > 0 ? (float)current / max : 0f; // Fraction

        // New phase: shows its name next to the title.
        void HandlePhase(int index)
        {
            if (m_label) m_label.text = string.IsNullOrEmpty(m_boss.PhaseName) ? m_title : $"{m_title}  <size=70%>· {m_boss.PhaseName}</size>"; // "EL REEMPLAZO · Copia"
        }

        // Beaten: the bar goes away.
        void HandleDefeated()
        {
            m_target = 0f; // Empty
            if (m_root) Destroy(m_root, 1.2f); // Let the drain finish
        }

        // Canvas with a dark frame, a fill and a title at the top center.
        void Build()
        {
            m_root = new GameObject("BossHealthBarUI", typeof(Canvas), typeof(CanvasScaler)); // Own canvas
            m_root.transform.SetParent(transform, false); // Tidy hierarchy
            var canvas = m_root.GetComponent<Canvas>(); // Canvas
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; // On top of the game
            canvas.sortingOrder = m_sortingOrder; // Above the HUD
            var scaler = m_root.GetComponent<CanvasScaler>(); // Resolution independence
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; // Scale with screen
            scaler.referenceResolution = new Vector2(1920, 1080); // Reference size

            var back = NewRect("Back", m_root.transform, new Vector2(0.3f, 0.9f), new Vector2(0.7f, 0.93f)); // Frame
            back.gameObject.AddComponent<Image>().color = m_backColor; // Ink black
            m_fill = NewRect("Fill", back, Vector2.zero, Vector2.one); // Fill area
            m_fill.offsetMin = new Vector2(4, 4); m_fill.offsetMax = new Vector2(-4, -4); // Inner margin
            m_fill.pivot = new Vector2(0f, 0.5f); // Shrinks to the left
            m_fill.gameObject.AddComponent<Image>().color = m_fillColor; // Bright blue

            var title = NewRect("Title", m_root.transform, new Vector2(0.3f, 0.935f), new Vector2(0.7f, 0.98f)); // Above the bar
            m_label = title.gameObject.AddComponent<TextMeshProUGUI>(); // Text
            m_label.alignment = TextAlignmentOptions.Center; // Centered
            m_label.fontSize = 36; // Size
            m_label.fontStyle = FontStyles.Bold; // Bold
            m_label.color = m_textColor; // Paper white
            m_label.raycastTarget = false; // No clicks
            m_label.text = m_title; // "EL REEMPLAZO"
        }

        // Creates a stretched RectTransform between two anchors.
        static RectTransform NewRect(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform)); // UI object
            var rt = (RectTransform)go.transform; // Its rect
            rt.SetParent(parent, false); // Under the parent
            rt.anchorMin = min; rt.anchorMax = max; // Anchors
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; // Fill the anchors
            return rt; // Ready
        }
    }
}
