using System.Collections; // Coroutines
using System.Collections.Generic; // Lists
using LastFrame.Collectibles; // MemoryTape
using LastFrame.Core; // SetFlow
using LastFrame.GameFeel; // CinematicDirector, FeelPopups, GameFeelDirector
using LastFrame.Player; // PlayerInputReader
using TMPro; // TextMeshPro
using UnityEngine; // MonoBehaviour

namespace LastFrame.Level // Level pieces of Last Frame
{
    /// <summary>
    /// 05/12: the film projector of the little cinema behind the vault (end of set 5). Ollie presses E and puts her five tapes
    /// in it: the reels fly into the projector one by one, the beam lights the screen, her memories flicker on it, she says a
    /// few words and the screen fades to the ending (21_Ending: three pictures and a happy ending, then the credits).
    /// Needs the last tape (the one El Reemplazo drops).
    /// </summary>
    public class CinemaProjector : MonoBehaviour // Ending trigger
    {
        [SerializeField] float m_radius = 2.2f; // Distance to use it
        [SerializeField] string m_readyPrompt = "E · Poner tus cintas"; // With the last tape
        [SerializeField] string m_noTapePrompt = "Te falta la última cinta"; // Without it
        [SerializeField] TextMeshPro m_prompt; // World prompt
        [SerializeField] Renderer m_outlineGlow; // Pulses while usable

        [Header("Show")]
        [SerializeField] Transform m_reelSlot; // Where the reels go in
        [SerializeField] Renderer m_screen; // Cinema screen (shows the memories)
        [SerializeField] GameObject m_beam; // Light cone (off until it plays)
        [SerializeField] Light m_beamLight; // Spot toward the screen
        [SerializeField] Material m_reelMaterial; // Reel look
        [SerializeField] int m_tapes = 5; // One per set
        [SerializeField] string[] m_memoryNames = { "Producción", "La investigación", "La aventura en peligro", "El escape", "El último fotograma" };
        [SerializeField] string m_nextScene = "21_Ending"; // Three pictures and the happy ending
        [SerializeField] Color m_ollieColor = new Color(1f, 0.72f, 0.38f);
        [SerializeField, TextArea] string[] m_lines =
        {
            "Producción, la investigación, la aventura, el escape... y el último fotograma.",
            "Cinco cintas. Cinco recuerdos. <wave>Todos míos.</wave>",
            "No soy un borrador viejo: soy Ollie... <bounce>¡y esta es mi historia!</bounce>",
        };

        bool m_used; PlayerInputReader m_player; Material m_screenMat; Color m_screenBase;

        void Awake()
        {
            if (m_beam) m_beam.SetActive(false);
            if (m_beamLight) m_beamLight.enabled = false;
            if (m_screen) { m_screenMat = m_screen.material; m_screenBase = m_screenMat.HasProperty("_BaseColor") ? m_screenMat.GetColor("_BaseColor") : Color.white; SetScreen(null, 0.25f); }
            if (m_prompt) m_prompt.gameObject.SetActive(false);
        }

        void Update()
        {
            if (m_used) return;
            if (!m_player) m_player = FindAnyObjectByType<PlayerInputReader>();
            if (!m_player) return;
            Vector3 d = m_player.transform.position - transform.position; d.y = 0f;
            bool near = d.sqrMagnitude <= m_radius * m_radius;
            bool ready = MemoryTape.HasTapeOfThisSet;
            if (m_prompt)
            {
                m_prompt.gameObject.SetActive(near);
                if (near) { m_prompt.text = ready ? LastFrame.GameFeel.KeyIcons.Prompt(m_readyPrompt) : m_noTapePrompt; var cam = Camera.main; if (cam) m_prompt.transform.rotation = cam.transform.rotation; }
            }
            if (m_outlineGlow && m_outlineGlow.material.HasProperty("_EmissionColor")) m_outlineGlow.material.SetColor("_EmissionColor", new Color(1f, 0.75f, 0.35f) * (near && ready ? 1.5f + Mathf.Sin(Time.time * 5f) : 0.4f));
            if (near && ready && m_player.InteractPressedThisFrame) Use();
        }

        /// <summary>Starts the ending show (E, or tests).</summary>
        public void Use()
        {
            if (m_used) return;
            m_used = true;
            if (m_prompt) m_prompt.gameObject.SetActive(false);
            StartCoroutine(ResultsThenShow()); // 09/12: the set 5 results come first
        }

        // Results of the set (continue or retry), then the ending show.
        IEnumerator ResultsThenShow()
        {
            var choice = new LastFrame.UI.SetResults.Choice(); // What the player picks
            yield return LastFrame.UI.SetResults.Play(choice); // How stealthy she was
            if (choice.Retry) { SetFlow.RetrySet(); yield break; } // The whole set 5 again (spends a retry)
            if (CinematicDirector.Instance) CinematicDirector.Play(Show());
            else SetFlow.LoadScene(m_nextScene);
        }

        IEnumerator Show()
        {
            var director = CinematicDirector.Instance;
            Vector3 slot = m_reelSlot ? m_reelSlot.position : transform.position + Vector3.up * 1.4f;
            yield return director.ShotOf(transform.position, null, 0.01f, 0.8f, 68f, 1.1f); // From above: the arena wall and the CINE sign stay out of the way
            director.ShowCaption("Ollie coloca sus cintas en el proyector...");

            // The reels fly in one by one.
            Vector3 from = m_player ? m_player.transform.position + Vector3.up * 1.2f : slot + Vector3.back * 2f;
            for (int i = 0; i < m_tapes; i++)
            {
                var reel = NewReel(from);
                Vector3 start = from + new Vector3((i - 2) * 0.45f, 0.3f, 0f);
                for (float t = 0f; t < 0.42f; t += Time.unscaledDeltaTime)
                {
                    float k = t / 0.42f;
                    reel.transform.position = Vector3.Lerp(start, slot, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.9f;
                    reel.transform.Rotate(0f, 0f, 720f * Time.unscaledDeltaTime, Space.Self);
                    yield return null;
                }
                Destroy(reel);
                string name = i < m_memoryNames.Length ? m_memoryNames[i] : "";
                FeelPopups.Show($"<bounce>Cinta {i + 1}</bounce>\n<size=70%>{name}</size>", slot + Vector3.up * 0.9f, new Color(1f, 0.85f, 0.45f), 1f, 1.1f);
                if (LastFrame.Audio.GameAudio.Instance) LastFrame.Audio.GameAudio.Instance.Play(LastFrame.Audio.SoundIds.PickTape, slot, 0.8f, 0.9f + i * 0.08f);
                UIJuice.Pop(transform, 1.08f, 0.25f);
                yield return Wait(0.18f);
            }
            director.HideCaption();

            // Lights out, beam on, the memories flicker on the screen.
            if (LastFrame.Audio.GameAudio.Instance) LastFrame.Audio.GameAudio.Instance.Play(LastFrame.Audio.SoundIds.Projector, transform.position);
            if (m_beam) m_beam.SetActive(true);
            if (m_beamLight) m_beamLight.enabled = true;
            if (m_screen) yield return director.ShotOf(m_screen.bounds.center, null, 0.01f, 1.05f, 22f, -0.6f);
            for (int n = 0; n < 4; n++)
            {
                var pic = Resources.Load<Texture2D>("Cintas/Cinta_" + (4 - n)); // Same order as the tapes (files numbered backwards)
                for (float t = 0f; t < 1.1f; t += Time.unscaledDeltaTime)
                {
                    float flicker = 0.85f + 0.15f * Mathf.PerlinNoise(Time.unscaledTime * 22f, n);
                    SetScreen(pic, Mathf.Min(1f, t * 4f) * flicker);
                    yield return null;
                }
            }
            SetScreen(null, 1.2f); // White light: the last frame is still to be shot

            // Ollie speaks.
            foreach (var line in m_lines)
            {
                director.ShowCaption($"<color=#{ColorUtility.ToHtmlStringRGB(m_ollieColor)}><b>Ollie:</b></color> {line}");
                yield return director.Hold(3.4f);
            }
            director.HideCaption();
            yield return director.FadeToBlack(1.2f);
            SetFlow.LoadScene(m_nextScene);
        }

        void SetScreen(Texture2D picture, float brightness)
        {
            if (!m_screenMat) return;
            if (m_screenMat.HasProperty("_BaseMap")) m_screenMat.SetTexture("_BaseMap", picture);
            Color c = picture ? Color.white : m_screenBase;
            if (m_screenMat.HasProperty("_BaseColor")) m_screenMat.SetColor("_BaseColor", c * Mathf.Clamp01(brightness));
            if (m_screenMat.HasProperty("_EmissionColor"))
            {
                m_screenMat.EnableKeyword("_EMISSION");
                if (m_screenMat.HasProperty("_EmissionMap")) m_screenMat.SetTexture("_EmissionMap", picture);
                m_screenMat.SetColor("_EmissionColor", Color.white * brightness * (picture ? 0.9f : 0.6f));
            }
        }

        GameObject NewReel(Vector3 at)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Cinta (vuelo)";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = at; go.transform.localScale = new Vector3(0.45f, 0.06f, 0.45f);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            if (m_reelMaterial) go.GetComponent<Renderer>().sharedMaterial = m_reelMaterial;
            return go;
        }

        static IEnumerator Wait(float seconds) { float end = Time.unscaledTime + seconds; while (Time.unscaledTime < end) yield return null; }

        void OnDrawGizmosSelected() { Gizmos.color = new Color(1f, 0.8f, 0.4f); Gizmos.DrawWireSphere(transform.position, m_radius); }
    }
}
