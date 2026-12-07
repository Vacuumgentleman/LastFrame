using TMPro; // TMP_Text
using UnityEngine; // MonoBehaviour
using UnityEngine.EventSystems; // Pointer and select events
using UnityEngine.SceneManagement; // sceneLoaded
using UnityEngine.UI; // Button

namespace LastFrame.GameFeel // Game feel (Feel) of Last Frame
{
    /// <summary>
    /// Juice for the main menu (05/12), added at runtime so the menu scene is not touched:
    /// the title waves and breathes (Text Animator), and every button grows, wiggles its label on hover/selection
    /// and stamps when clicked (Feel). Works with mouse and gamepad/keyboard navigation.
    /// </summary>
    public class MenuJuice : MonoBehaviour // Main menu juice
    {
        [SerializeField] string m_titleKey = "CARICATURAS"; // Text that identifies the title

        TMP_Text m_title; Vector3 m_titleScale; // Title

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init() { SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded; }

        static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            var menu = FindAnyObjectByType<LastFrame.UI.MainMenuController>(FindObjectsInactive.Include);
            if (menu && !menu.GetComponent<MenuJuice>()) menu.gameObject.AddComponent<MenuJuice>();
        }

        void Start()
        {
            foreach (var t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include))
                if (t.text.ToUpperInvariant().Contains(m_titleKey)) { m_title = t; break; }
            if (m_title)
            {
                string[] lines = m_title.text.Split('\n');
                string juiced = "<wave a=0.35 f=0.5>" + lines[0] + "</wave>";
                for (int i = 1; i < lines.Length; i++) juiced += "\n<bounce a=0.25 f=0.6>" + lines[i] + "</bounce>";
                UIJuice.SetText(m_title, juiced);
                m_titleScale = m_title.transform.localScale;
            }
            foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Include))
                if (!b.GetComponent<MenuButtonJuice>()) b.gameObject.AddComponent<MenuButtonJuice>();
        }

        void Update()
        {
            if (m_title) m_title.transform.localScale = m_titleScale * (1f + Mathf.Sin(Time.unscaledTime * 1.6f) * 0.015f); // Breathing
        }
    }

    /// <summary>Hover / select / click juice for one menu button.</summary>
    public class MenuButtonJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler, IPointerClickHandler, ISubmitHandler
    {
        TMP_Text m_label; string m_plain; Vector3 m_base; bool m_hot; float m_k; bool m_driveScale; // State

        void Awake()
        {
            m_label = GetComponentInChildren<TMP_Text>(true);
            if (m_label) m_plain = m_label.text;
            m_base = transform.localScale;
            m_driveScale = !GetComponent("MenuButtonAnimation"); // The team's hover scale wins when present
        }

        void OnDisable() { m_hot = false; m_k = 0f; if (m_driveScale) transform.localScale = m_base; Label(false); }

        void Update()
        {
            if (!m_driveScale) return; // Only the label animates
            m_k = Mathf.MoveTowards(m_k, m_hot ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            float e = 1f - (1f - m_k) * (1f - m_k); // Ease out
            transform.localScale = m_base * (1f + 0.09f * e);
        }

        void Hot(bool on) { if (m_hot == on) return; m_hot = on; Label(on); }

        void Label(bool on)
        {
            if (!m_label || m_plain == null) return;
            UIJuice.SetText(m_label, on ? "<wave a=0.4>" + m_plain + "</wave>" : m_plain);
        }

        public void OnPointerEnter(PointerEventData e) => Hot(true);
        public void OnPointerExit(PointerEventData e) => Hot(false);
        public void OnSelect(BaseEventData e) => Hot(true);
        public void OnDeselect(BaseEventData e) => Hot(false);
        public void OnPointerClick(PointerEventData e) { if (m_label) UIJuice.Pop(m_label.transform, 1.25f, 0.25f); } // Label stamps (the button scale is driven above)
        public void OnSubmit(BaseEventData e) { if (m_label) UIJuice.Pop(m_label.transform, 1.25f, 0.25f); } // Label stamps (the button scale is driven above)
    }
}
