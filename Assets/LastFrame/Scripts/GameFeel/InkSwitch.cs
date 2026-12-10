using System; // Action
using LastFrame.Core; // IDamageable, IInkTarget, DamageInfo
using MoreMountains.Feedbacks; // MMF_Player
using TMPro; // TextMeshPro
using UnityEngine; // MonoBehaviour
using UnityEngine.Events; // UnityEvent

namespace LastFrame.GameFeel // Game feel (Feel) of Last Frame
{
    /// <summary>
    /// 05/12: a button on a wall that is pressed with a drop of ink (the same idea as the ON AIR sign of set 1, but for any set).
    /// It blinks with a hint until hit; then it lights up, turns objects on or off and fires its event (open a shortcut,
    /// drop a light rig, rewind the boss projectors...). With m_rearmSeconds > 0 it can be pressed again later.
    /// It does not count for the set 1 exit (that is InkTarget). 05/12: a corrector hit presses it too (m_meleeToo), and
    /// m_tutorialCaption plays a short paused shot of the button the first time Ollie walks up to one.
    /// </summary>
    public class InkSwitch : MonoBehaviour, IDamageable, IInkTarget // Ink button
    {
        [SerializeField] Renderer m_button; // Lit part (empty = first renderer in children)
        [SerializeField] string m_hint = "<bounce>¡Tinta aquí!</bounce>"; // Floating hint while ready
        [SerializeField] string m_popup = "<bounce>¡Clic!</bounce>"; // Word that pops when it is hit
        [Tooltip("Message on screen when it is hit (empty = none).")]
        [SerializeField] string m_toast = ""; // What it did
        [SerializeField] float m_hintDistance = 11f; // Hint shown when Ollie is this close
        [SerializeField] Color m_onColor = new Color(0.35f, 0.75f, 1f); // Ink blue
        [Tooltip("0 = single use. Otherwise seconds until it can be pressed again.")]
        [SerializeField] float m_rearmSeconds = 0f; // Reusable button

        [Header("What it does")]
        [SerializeField] GameObject[] m_enable; // Turned on when hit
        [SerializeField] GameObject[] m_disable; // Turned off when hit (never destroyed)
        [SerializeField] UnityEvent m_onHit = new UnityEvent(); // Anything else
        [Tooltip("Optional: a noise is made here when hit (an alarm bell, a falling prop). Guards within the radius go to look.")]
        [SerializeField] Transform m_noiseAt; // Distraction point
        [SerializeField] float m_noiseRadius = 14f; // Who hears it
        [SerializeField] string m_noiseWord = "<shake>¡ALARMA!</shake>"; // Word over the noise point
        [SerializeField] int m_alarmRings = 4; // Times the alarm sounds
        [SerializeField] float m_alarmGap = 0.5f; // Seconds between rings
        [SerializeField] float m_alarmVolume = 2f; // Over 1 = as loud as the library allows
        [Tooltip("05/12: off = only ink presses it (old behaviour). On = a corrector hit works too.")]
        [SerializeField] bool m_meleeToo = true; // Melee or ranged
        [Tooltip("05/12: short paused cinematic the first time Ollie walks up to a button of this kind in the run (empty = none).")]
        [SerializeField, TextArea] string m_tutorialCaption = ""; // e.g. what the alarm does
        [SerializeField] float m_tutorialDistance = 7f; // Meters to trigger it
        static readonly System.Collections.Generic.HashSet<string> s_tutorialsShown = new System.Collections.Generic.HashSet<string>(); // Once per run and caption
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() => s_tutorialsShown.Clear();

        public bool IsReady => !m_used && Time.time >= m_readyAt; // Can be hit now
        public Vector3 InkAimPoint => m_button ? m_button.bounds.center : transform.position; // The pen flies here
        public event Action<InkSwitch> OnPressed; // Code listeners (BossArena, sounds)

        bool m_used; float m_readyAt; // State
        Material m_mat; Color m_baseColor; bool m_hasEmission; Light m_light; // Look
        TextMeshPro m_hintText; Transform m_player; MMF_Player m_feedback; // Hint and Feel

        void Awake()
        {
            if (!m_button) m_button = GetComponentInChildren<Renderer>();
            if (m_button)
            {
                m_mat = m_button.material; // Instance
                m_baseColor = m_mat.HasProperty("_BaseColor") ? m_mat.GetColor("_BaseColor") : Color.white;
                m_hasEmission = m_mat.HasProperty("_EmissionColor");
                if (!GetComponentInChildren<Collider>()) // Hitbox a bit bigger than the button (far shots)
                {
                    var box = gameObject.AddComponent<BoxCollider>();
                    Bounds b = m_button.bounds;
                    box.center = transform.InverseTransformPoint(b.center);
                    Vector3 size = transform.InverseTransformVector(b.size); size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                    box.size = size + new Vector3(0.6f, 0.6f, 0.6f);
                }
            }
            var lg = new GameObject("Luz (botón de tinta)"); lg.transform.SetParent(transform, false);
            lg.transform.position = InkAimPoint + Vector3.up * 0.3f;
            m_light = lg.AddComponent<Light>(); m_light.type = LightType.Point; m_light.range = 3.5f; m_light.color = m_onColor; m_light.intensity = 0f;
            BuildHint();
            m_feedback = BuildFeedback();
            SetLit(0.2f);
        }

        void Start() { var h = FindAnyObjectByType<LastFrame.Player.PlayerHealth>(); if (h) m_player = h.transform; }

        void Update()
        {
            bool ready = IsReady;
            if (ready) SetLit(0.2f + 0.3f * (Mathf.Sin(Time.time * 5f) * 0.5f + 0.5f)); // Blinks: "something to do here"
            else if (!m_used) SetLit(Mathf.Lerp(1.6f, 0.1f, 1f - Mathf.Clamp01((m_readyAt - Time.time) / Mathf.Max(0.01f, m_rearmSeconds)))); // Fades while it rearms
            TryTutorial();
            if (!m_hintText) return;
            bool near = false;
            if (ready && m_player && !CinematicDirector.IsPlaying) { Vector3 d = m_player.position - transform.position; d.y = 0f; near = d.sqrMagnitude < m_hintDistance * m_hintDistance; } // Hidden during cinematics
            if (m_hintText.gameObject.activeSelf != near) m_hintText.gameObject.SetActive(near);
            var cam = Camera.main;
            if (near && cam) { m_hintText.transform.rotation = cam.transform.rotation; m_hintText.transform.position = InkAimPoint + Vector3.up * 0.8f - cam.transform.forward * 1.2f; }
        }

        // 05/12: the first time Ollie comes near, the level pauses and the camera shows the button with what it does.
        void TryTutorial()
        {
            if (string.IsNullOrEmpty(m_tutorialCaption) || !m_player || !IsReady || s_tutorialsShown.Contains(m_tutorialCaption) || !CinematicDirector.Instance) return;
            Vector3 d = m_player.position - transform.position; d.y = 0f;
            if (d.sqrMagnitude > m_tutorialDistance * m_tutorialDistance) return;
            s_tutorialsShown.Add(m_tutorialCaption);
            CinematicDirector.Play(Tutorial());
        }

        System.Collections.IEnumerator Tutorial()
        {
            var director = CinematicDirector.Instance;
            SetLit(1.4f);
            yield return director.ShotOf(InkAimPoint, m_tutorialCaption, 3.6f, 0.75f, 40f, 0f);
            yield return director.ReturnToPlayer();
        }

        public void TakeDamage(DamageInfo info)
        {
            if (!IsReady) return;
            if (info.Type != DamageType.Ink && !m_meleeToo) { ScreenToast.Show("Este botón se activa con <wave>tinta</wave> (pluma)", m_onColor); return; }
            if (m_rearmSeconds > 0f) m_readyAt = Time.time + m_rearmSeconds; else m_used = true;
            SetLit(1.8f);
            if (m_hintText) m_hintText.gameObject.SetActive(false);
            m_feedback.PlayFeedbacks(InkAimPoint, 1f);
            if (!string.IsNullOrEmpty(m_popup)) FeelPopups.Show(m_popup, InkAimPoint + Vector3.up * 0.8f, m_onColor, 1.1f, 1.6f);
            if (!string.IsNullOrEmpty(m_toast)) ScreenToast.Show(m_toast, m_onColor, 2.6f);
            if (m_enable != null) foreach (var g in m_enable) if (g) g.SetActive(true);
            if (m_disable != null) foreach (var g in m_disable) if (g) g.SetActive(false);
            if (m_noiseAt) // Distraction: guards near that point go to look
            {
                LastFrame.Core.NoiseEvents.Emit(m_noiseAt.position, m_noiseRadius, NoiseSource.InkImpact);
                StartCoroutine(Ring()); // 05/12: louder (not faded by distance) and longer
                if (!string.IsNullOrEmpty(m_noiseWord)) FeelPopups.Show(m_noiseWord, m_noiseAt.position + Vector3.up * 2f, new Color(1f, 0.8f, 0.3f), 1.2f, 1.8f);
            }
            m_onHit?.Invoke();
            OnPressed?.Invoke(this);
        }

        // The alarm rings a few times at full volume, wherever Ollie is (the distance fade made it almost silent).
        System.Collections.IEnumerator Ring()
        {
            var audio = LastFrame.Audio.GameAudio.Instance;
            if (audio && audio.Has(LastFrame.Audio.SoundIds.SetAlarm)) { audio.Play(LastFrame.Audio.SoundIds.SetAlarm, null, m_alarmVolume, 1f); yield break; } // 09/12: a real alarm bell, played once (it is long)
            for (int i = 0; i < m_alarmRings; i++)
            {
                if (LastFrame.Audio.GameAudio.Instance) LastFrame.Audio.GameAudio.Instance.Play(LastFrame.Audio.SoundIds.CamAlarm, null, m_alarmVolume, 1f);
                yield return new WaitForSeconds(m_alarmGap);
            }
        }

        void SetLit(float k)
        {
            if (!m_mat) return;
            if (m_mat.HasProperty("_BaseColor")) m_mat.SetColor("_BaseColor", Color.Lerp(m_baseColor * 0.4f, m_onColor, Mathf.Clamp01(k)));
            if (m_hasEmission) { m_mat.EnableKeyword("_EMISSION"); m_mat.SetColor("_EmissionColor", m_onColor * k); }
            if (m_light) m_light.intensity = k * 1.5f;
        }

        void BuildHint()
        {
            var hg = new GameObject("Pista (botón de tinta)"); hg.transform.SetParent(transform, false);
            hg.transform.position = InkAimPoint + Vector3.up * 0.75f;
            m_hintText = hg.AddComponent<TextMeshPro>();
            var popups = FeelPopups.Instance; var fonts = UIFonts.Get();
            if (fonts && fonts.Body) m_hintText.font = fonts.Body; else if (popups && popups.Font) m_hintText.font = popups.Font;
            m_hintText.fontSize = 3f; m_hintText.alignment = TextAlignmentOptions.Center; m_hintText.textWrappingMode = TextWrappingModes.NoWrap;
            m_hintText.color = m_onColor; UIJuice.Outline(m_hintText, 0.14f, new Color32(20, 14, 28, 255));
            m_hintText.rectTransform.sizeDelta = new Vector2(8f, 1.5f);
            var anim = hg.AddComponent<Febucci.TextAnimatorForUnity.TextMeshPro.TextAnimator_TMP>();
            if (UIJuice.Settings) anim.sharedSettings = UIJuice.Settings; else if (popups && popups.AnimatorSettings) anim.sharedSettings = popups.AnimatorSettings;
            anim.SetText(m_hint.Replace("<bounce>", "<bounce a=0.2>"));
            hg.SetActive(false);
        }

        MMF_Player BuildFeedback()
        {
            var go = new GameObject("Feel · Botón de tinta"); go.transform.SetParent(transform, false);
            var p = go.AddComponent<MMF_Player>();
            p.InitializationMode = MMFeedbacks.InitializationModes.Script; p.CanPlayWhileAlreadyPlaying = true;
            if (m_button)
            {
                var s = (MMF_SquashAndStretch)p.AddFeedback(typeof(MMF_SquashAndStretch));
                s.SquashAndStretchTarget = m_button.transform; s.AnimateScaleDuration = 0.25f; s.RemapCurveZero = 1f; s.RemapCurveOne = 1.4f;
            }
            var shake = (MMF_CameraShake)p.AddFeedback(typeof(MMF_CameraShake));
            shake.CameraShakeProperties = new MMCameraShakeProperties(0.2f, 1.2f, 30f);
            shake.Timing.TimescaleMode = TimescaleModes.Unscaled;
            p.Initialization();
            return p;
        }
    }
}
