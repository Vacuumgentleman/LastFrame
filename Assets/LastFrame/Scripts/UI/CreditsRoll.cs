using System.Collections; // Coroutines
using System.Collections.Generic; // Lists
using LastFrame.Core; // SetFlow
using LastFrame.GameFeel; // UIJuice, UIFonts
using TMPro; // TextMeshProUGUI
using UnityEngine; // MonoBehaviour
using UnityEngine.SceneManagement; // Back to the menu
using UnityEngine.UI; // Canvas, Image

namespace LastFrame.UI // UI scripts of Last Frame
{
    /// <summary>
    /// 05/12: animated credits of Last Frame by The Strokes. Builds its own canvas and shows a sequence of cards: every line
    /// rises, fades and pops in one after another with Text Animator effects, holds, and the card fades out. Team (roles with
    /// their industry names), mentors, assets and tools, the AI note, a memorial for Olivia with her photo, and a last thank you.
    /// Any key shortens a card; at the end any key goes back to the main menu.
    /// The old credits of the scene (Lau, CreditsController) stay in the scene, turned off.
    /// </summary>
    public class CreditsRoll : MonoBehaviour // Animated credits
    {
        [SerializeField] Sprite m_filmFrame; // Film border around the screen
        [SerializeField] Sprite m_olivia; // Memorial photo
        [SerializeField] Color m_background = new Color(0.09f, 0.06f, 0.11f); // Ink night
        [SerializeField] Color m_gold = new Color(0.89f, 0.74f, 0.45f); // #E2BD73, same as the old credits
        [SerializeField] Color m_paper = new Color(0.95f, 0.87f, 0.75f); // #F1DFC0
        [SerializeField] float m_lineStagger = 0.32f; // Seconds between lines of a card
        [SerializeField] float m_lineIn = 0.55f; // Rise and fade of each line
        [SerializeField] bool m_showLeaveHint = false; // 06/12: off, Olivia's card ends clean (any key still returns to the menu)

        RectTransform m_stage; TMP_FontAsset m_title, m_body; bool m_skip, m_canLeave, m_leaving; CanvasGroup m_all;

        struct Member { public string Initials, Name, Roles; }

        static readonly Member[] k_team =
        {
            new Member { Initials = "JS", Name = "Juan Sebastián Gravini Contreras", Roles = "Project Manager · Game Programmer\nGame & Level Designer · Sound Designer" },
            new Member { Initials = "DA", Name = "Daniel Esteban Ardila Alzate", Roles = "Game Programmer · UX Designer\nTechnical Writer (Documentation)" },
            new Member { Initials = "OP", Name = "Oscar Alberto Pinedo Camacho", Roles = "Game Artist · 2D Animator" },
            new Member { Initials = "LM", Name = "Laura Muñoz Pérez", Roles = "UI/UX Designer · 3D Modeler" },
        };

        void Start()
        {
            Time.timeScale = 1f;
            var fonts = UIFonts.Get();
            if (fonts) { m_title = fonts.Title; m_body = fonts.Body; }
            BuildCanvas();
            StartCoroutine(Play());
        }

        void Update()
        {
            if (m_leaving) return;
            if (PlaceholderUI.AnyPressed()) { if (m_canLeave) StartCoroutine(Leave()); else m_skip = true; }
        }

        // ---------- Sequence ----------

        IEnumerator Play()
        {
            yield return Card(5f, c =>
            {
                Line(c, "Una producción de", 34, m_paper, "<wave a=0.3>{0}</wave>");
                Line(c, "THE STROKES", 120, m_gold, "<bounce a=0.4>{0}</bounce>", m_title);
                Space(c, 30);
                Line(c, "LAST FRAME", 64, m_paper, "<wave a=0.2>{0}</wave>", m_title);
            });

            yield return Card(9f, c =>
            {
                Line(c, "El equipo", 64, m_gold, "<bounce a=0.3>{0}</bounce>", m_title);
                Space(c, 20);
                var grid = Grid(c);
                foreach (var m in k_team) MemberBox(grid, m);
            });

            yield return Card(8f, c =>
            {
                Line(c, "A nuestras mentoras", 56, m_gold, "<bounce a=0.3>{0}</bounce>", m_title);
                Space(c, 10);
                Line(c, "Paola Ballén", 46, m_paper, "{0}");
                Line(c, "Natalia Hernández", 46, m_paper, "{0}");
                Line(c, "Alejandra Cardona", 46, m_paper, "{0}");
                Space(c, 30);
                Line(c, "Generation Colombia", 56, m_gold, "<wave a=0.3>{0}</wave>", m_title);
                Line(c, "Por darnos la oportunidad de aprender, crecer y convertir nuestras ideas en un juego.", 30, m_paper, "<i>{0}</i>");
            });

            yield return Card(9f, c =>
            {
                Line(c, "Assets utilizados", 56, m_gold, "<bounce a=0.3>{0}</bounce>", m_title);
                Space(c, 10);
                Credit(c, "Personajes enemigos", "100 Fantasy Characters Mega Pack · Blackthornprod");
                Credit(c, "Game feel", "Feel · More Mountains");
                Credit(c, "Texto animado", "Text Animator for Unity · Febucci");
                Credit(c, "Estilo visual", "Flat Kit · Dustyroom");
                Credit(c, "Sentidos de los guardias", "Senses Pack (CatBorg AI Framework) · CatBorg");
            });

            yield return Card(9f, c =>
            {
                Line(c, "Herramientas y tipografías", 56, m_gold, "<bounce a=0.3>{0}</bounce>", m_title);
                Space(c, 10);
                Credit(c, "Motor", "Unity 6 · Universal Render Pipeline");
                Credit(c, "Paquetes de Unity", "Cinemachine · TextMesh Pro · ProBuilder · AI Navigation · Input System");
                Credit(c, "Modelado 3D", "Blender");
                Credit(c, "Tipografías", "Caprasimo · DynaPuff · Dancing Script\n<size=80%>SIL Open Font License 1.1</size>");
            });

            yield return Card(7f, c =>
            {
                Line(c, "Uso de inteligencia artificial", 48, m_gold, "{0}", m_title);
                Space(c, 10);
                Line(c, "Durante el desarrollo de Last Frame se usaron herramientas de inteligencia artificial como apoyo en los recursos visuales y en el diseño intencionado de los enemigos.", 32, m_paper, "{0}");
                Line(c, "Las ideas, las decisiones y el corazón del juego son del equipo.", 32, m_paper, "<i>{0}</i>");
            });

            yield return Card(12f, c =>
            {
                Line(c, "Gracias", 110, m_gold, "<bounce a=0.4>{0}</bounce>", m_title);
                Space(c, 10);
                Line(c, "A todo el equipo de The Strokes, que hizo posible este proyecto con talento, paciencia y mucho corazón.", 34, m_paper, "{0}");
                Line(c, "A Generation Colombia y a nuestras mentoras, por creer en nosotros y acompañarnos en cada paso.", 34, m_paper, "{0}");
                Line(c, "Y a ti, por jugar Last Frame y acompañar a Ollie hasta su último fotograma.", 34, m_paper, "{0}");
                Line(c, "<3", 72, new Color(0.95f, 0.42f, 0.45f), "<bounce a=0.6><noparse>{0}</noparse></bounce>", m_title);
                Space(c, 10);
                Line(c, "THE STROKES · 2026", 40, m_gold, "<wave a=0.25>{0}</wave>", m_title);
            });

            // 05/12: Olivia is literally the last frame. Her card stays; only a small hint appears later in the corner.
            var last = NewCard();
            Line(last, "En memoria de", 36, m_paper, "<wave a=0.15>{0}</wave>");
            Photo(last, m_olivia, 330f);
            Line(last, "Olivia", 96, m_gold, "<wave a=0.2>{0}</wave>", m_title);
            Line(last, "29 de noviembre de 2026", 30, m_paper, "{0}");
            Space(last, 10);
            Line(last, "Nos acompañaste al inicio de cada línea del proyecto y nos sacaste una sonrisa a todos junto a tu hermana.\nPese a que no puedas acompañarnos hasta el final, siempre serás parte del último fotograma.", 32, m_paper, "<i>{0}</i>");
            yield return Reveal(last, true);
            yield return Wait(6f);
            if (m_showLeaveHint)
            {
                var hintRect = NewRect("Volver al menú", m_stage); hintRect.anchorMin = new Vector2(0f, 0f); hintRect.anchorMax = new Vector2(1f, 0f); hintRect.pivot = new Vector2(0.5f, 1f); hintRect.sizeDelta = new Vector2(0f, 50f); hintRect.anchoredPosition = new Vector2(0f, -8f);
                var hint = hintRect.gameObject.AddComponent<TextMeshProUGUI>(); hint.alignment = TextAlignmentOptions.Center; hint.raycastTarget = false;
                UIJuice.ContinueHint(hint, "Pulsa cualquier tecla para volver al menú");
                hint.fontSize = 26f; hint.alpha = 0f;
                for (float t = 0f; t < 1.5f; t += Time.unscaledDeltaTime) { hint.alpha = t / 1.5f * 0.75f; yield return null; }
            }
            m_canLeave = true;
        }

        IEnumerator Card(float hold, System.Action<RectTransform> fill, bool softer = false)
        {
            var card = NewCard();
            fill(card);
            yield return Reveal(card, softer);
            m_skip = false;
            for (float t = 0f; t < hold && !m_skip; t += Time.unscaledDeltaTime) yield return null;
            m_skip = false;
            var group = card.GetComponent<CanvasGroup>();
            for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime) { group.alpha = 1f - t / 0.6f; card.anchoredPosition = new Vector2(0f, t * 60f); yield return null; }
            Destroy(card.gameObject);
        }

        // Every child rises and fades in, one after another, with a small pop.
        IEnumerator Reveal(RectTransform card, bool softer)
        {
            var items = new List<RectTransform>();
            foreach (RectTransform child in card) items.Add(child);
            var groups = new List<CanvasGroup>();
            foreach (var it in items) { var g = it.gameObject.AddComponent<CanvasGroup>(); g.alpha = 0f; groups.Add(g); }
            Canvas.ForceUpdateCanvases();
            card.GetComponent<CanvasGroup>().alpha = 1f;
            for (int i = 0; i < items.Count; i++)
            {
                StartCoroutine(RiseIn(items[i], groups[i], softer));
                foreach (RectTransform sub in items[i]) if (sub.GetComponent<LayoutElement>() && sub.name == "Miembro") { yield return Wait(m_lineStagger); StartCoroutine(RiseIn(sub, sub.GetComponent<CanvasGroup>(), softer)); }
                yield return Wait(m_skip ? 0.02f : m_lineStagger * (softer ? 1.6f : 1f));
            }
            yield return Wait(m_lineIn);
        }

        IEnumerator RiseIn(RectTransform item, CanvasGroup group, bool softer)
        {
            var content = item.childCount > 0 ? item.GetChild(0) as RectTransform : null;
            Vector2 home = content ? content.anchoredPosition : Vector2.zero;
            float dur = m_lineIn * (softer ? 1.8f : 1f);
            if (!softer) UIJuice.Pop(item, 1.08f, dur);
            for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / dur);
                group.alpha = k;
                if (content) content.anchoredPosition = home + Vector2.down * 40f * (1f - k);
                yield return null;
            }
            group.alpha = 1f;
            if (content) content.anchoredPosition = home;
        }

        IEnumerator Leave()
        {
            m_leaving = true;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime) { m_all.alpha = 1f - t; yield return null; }
            SceneManager.LoadScene(SetFlow.MainMenu);
        }

        static IEnumerator Wait(float s) { for (float t = 0f; t < s; t += Time.unscaledDeltaTime) yield return null; }

        // ---------- Building blocks ----------

        void BuildCanvas()
        {
            var go = new GameObject("Créditos animados (canvas)", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 50;
            var scaler = go.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = 0.5f;
            m_all = go.AddComponent<CanvasGroup>();
            var bg = NewRect("Fondo", go.transform); Stretch(bg); bg.gameObject.AddComponent<Image>().color = m_background;
            m_stage = NewRect("Escenario", go.transform); Stretch(m_stage); m_stage.offsetMin = new Vector2(230f, 175f); m_stage.offsetMax = new Vector2(-230f, -175f);
            if (m_filmFrame) { var fr = NewRect("Marco de película", go.transform); Stretch(fr); var img = fr.gameObject.AddComponent<Image>(); img.sprite = m_filmFrame; img.raycastTarget = false; img.color = new Color(1f, 1f, 1f, 0.9f); }
        }

        RectTransform NewCard()
        {
            var card = NewRect("Tarjeta", m_stage); Stretch(card);
            card.gameObject.AddComponent<CanvasGroup>().alpha = 0f;
            var v = card.gameObject.AddComponent<VerticalLayoutGroup>();
            v.childAlignment = TextAnchor.MiddleCenter; v.spacing = 14f; v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandHeight = false; v.childForceExpandWidth = true;
            return card;
        }

        // A line is a holder (animated by Reveal) with the text inside (it rises inside the holder).
        TextMeshProUGUI Line(RectTransform card, string text, float size, Color color, string format, TMP_FontAsset font = null)
        {
            var holder = NewRect("Línea", card);
            var tr = NewRect("Texto", holder); Stretch(tr);
            var t = tr.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font ? font : m_body ? m_body : t.font; t.fontSize = size; t.color = color; t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.Normal; t.raycastTarget = false;
            UIJuice.Outline(t, 0.18f, new Color32(24, 14, 30, 255));
            string value = string.Format(format, text);
            t.text = value; // Layout size first
            var le = holder.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = Mathf.Max(size * 1.25f, t.GetPreferredValues(value, 1440f, 0f).y + 6f);
            UIJuice.SetText(t, value);
            return t;
        }

        void Space(RectTransform card, float h) { var s = NewRect("Espacio", card); s.gameObject.AddComponent<LayoutElement>().preferredHeight = h; }

        void Credit(RectTransform card, string what, string who)
        {
            Line(card, what, 28, m_gold, "{0}");
            Line(card, who, 40, m_paper, "{0}");
        }

        RectTransform Grid(RectTransform card)
        {
            var holder = NewRect("Equipo", card);
            holder.gameObject.AddComponent<LayoutElement>().preferredHeight = 2 * 215f + 30f;
            var g = holder.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(720f, 215f); g.spacing = new Vector2(40f, 30f); g.childAlignment = TextAnchor.MiddleCenter; g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = 2;
            return holder;
        }

        // Box like the team page: initials in a gold circle, name and roles.
        void MemberBox(RectTransform grid, Member m)
        {
            var box = NewRect("Miembro", grid);
            box.gameObject.AddComponent<LayoutElement>();
            var inner = NewRect("Caja", box); Stretch(inner);
            inner.gameObject.AddComponent<Image>().color = new Color(0.15f, 0.11f, 0.13f, 0.95f);
            var circle = NewRect("Iniciales", inner); circle.anchorMin = circle.anchorMax = new Vector2(0f, 0.5f); circle.pivot = new Vector2(0f, 0.5f); circle.sizeDelta = new Vector2(110f, 110f); circle.anchoredPosition = new Vector2(30f, 0f);
            circle.gameObject.AddComponent<Image>().color = new Color(0.83f, 0.63f, 0.3f);
            var ini = NewRect("Texto", circle); Stretch(ini);
            var it = ini.gameObject.AddComponent<TextMeshProUGUI>(); it.font = m_title ? m_title : it.font; it.fontSize = 44; it.color = new Color(0.16f, 0.1f, 0.08f); it.alignment = TextAlignmentOptions.Center; it.text = m.Initials;
            var name = NewRect("Nombre", inner); name.anchorMin = new Vector2(0f, 0.5f); name.anchorMax = new Vector2(1f, 1f); name.offsetMin = new Vector2(165f, 0f); name.offsetMax = new Vector2(-20f, -14f);
            var nt = name.gameObject.AddComponent<TextMeshProUGUI>(); nt.font = m_title ? m_title : nt.font; nt.fontSize = 30; nt.color = m_paper; nt.alignment = TextAlignmentOptions.BottomLeft; nt.enableAutoSizing = true; nt.fontSizeMin = 20; nt.fontSizeMax = 30;
            UIJuice.SetText(nt, "<wave a=0.15>" + m.Name + "</wave>");
            var roles = NewRect("Roles", inner); roles.anchorMin = new Vector2(0f, 0f); roles.anchorMax = new Vector2(1f, 0.5f); roles.offsetMin = new Vector2(165f, 10f); roles.offsetMax = new Vector2(-20f, -4f);
            var rt = roles.gameObject.AddComponent<TextMeshProUGUI>(); rt.font = m_body ? m_body : rt.font; rt.fontSize = 23; rt.color = m_gold; rt.alignment = TextAlignmentOptions.TopLeft; rt.enableAutoSizing = true; rt.fontSizeMin = 15; rt.fontSizeMax = 23; rt.text = m.Roles;
            box.gameObject.AddComponent<CanvasGroup>().alpha = 0f;
        }

        void Photo(RectTransform card, Sprite sprite, float size)
        {
            var holder = NewRect("Foto", card);
            holder.gameObject.AddComponent<LayoutElement>().preferredHeight = size + 24f;
            var frame = NewRect("Marco", holder); frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.5f); frame.sizeDelta = new Vector2(size * 0.78f + 24f, size + 24f);
            frame.gameObject.AddComponent<Image>().color = m_gold;
            var pic = NewRect("Imagen", frame); Stretch(pic); pic.offsetMin = new Vector2(12f, 12f); pic.offsetMax = new Vector2(-12f, -12f);
            var img = pic.gameObject.AddComponent<Image>(); img.sprite = sprite; img.preserveAspect = true; img.color = sprite ? Color.white : m_background;
        }

        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
    }
}
