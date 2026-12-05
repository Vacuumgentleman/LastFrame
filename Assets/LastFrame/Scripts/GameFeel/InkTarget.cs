using System; // Action
using LastFrame.Core; // IDamageable, IInkTarget, DamageInfo
using MoreMountains.Feedbacks; // MMF_Player
using TMPro; // TextMeshPro
using UnityEngine; // MonoBehaviour

namespace LastFrame.GameFeel // Game feel (Feel) of Last Frame
{
    /// <summary>
    /// Something high on a wall that only ink can reach (05/12, second pass of the set 1 tutorial): the ON AIR sign next to
    /// the exit. It stays dim and blinks a hint until a drop of ink hits it; then it lights up ("al aire") and the exit
    /// door counts it as done. The pen aims at it when the mouse is over it (IInkTarget). The corrector cannot reach it.
    /// </summary>
    public class InkTarget : MonoBehaviour, IDamageable, IInkTarget // Ink switch
    {
        [SerializeField] Renderer m_sign; // Lit part (empty = first renderer in children)
        [SerializeField] Light m_light; // Optional light that turns on (empty = one is created)
        [SerializeField] string m_hint = "<bounce>¡Tinta aquí!</bounce>"; // Floating hint while not hit
        [SerializeField] float m_hintDistance = 13f; // Shown when Ollie is this close
        [SerializeField] Color m_onColor = new Color(1f, 0.25f, 0.2f); // ON AIR red

        public bool IsHit { get; private set; } // True once hit with ink
        public Vector3 InkAimPoint => m_sign ? m_sign.bounds.center : transform.position; // The pen flies here
        public static event Action<InkTarget> OnAnyHit; // Tutorial, door

        Material m_mat; Color m_baseColor, m_emission; bool m_hasEmission; // Sign look
        TextMeshPro m_hintText; Transform m_player; MMF_Player m_hitFeedback; // Hint and Feel

        /// <summary>True when every ink target of the scene was hit (or there is none).</summary>
        public static bool AllHit()
        {
            foreach (var t in FindObjectsByType<InkTarget>()) if (!t.IsHit) return false;
            return true;
        }

        void Awake()
        {
            if (!m_sign) m_sign = GetComponentInChildren<Renderer>();
            if (m_sign)
            {
                m_mat = m_sign.material; // Instance
                m_baseColor = m_mat.HasProperty("_BaseColor") ? m_mat.GetColor("_BaseColor") : Color.white;
                m_hasEmission = m_mat.HasProperty("_EmissionColor");
                m_emission = m_hasEmission ? m_mat.GetColor("_EmissionColor") : Color.black;
                if (!GetComponentInChildren<Collider>()) // Hitbox a bit bigger than the sign (far shots)
                {
                    var box = gameObject.AddComponent<BoxCollider>();
                    Bounds b = m_sign.bounds;
                    box.center = transform.InverseTransformPoint(b.center);
                    Vector3 size = transform.InverseTransformVector(b.size); size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                    box.size = size + new Vector3(0.6f, 0.6f, 0.6f);
                }
            }
            if (!m_light)
            {
                var lg = new GameObject("Luz ON AIR (tinta)"); lg.transform.SetParent(transform, false);
                lg.transform.position = InkAimPoint - transform.forward * 0.6f;
                m_light = lg.AddComponent<Light>(); m_light.type = LightType.Point; m_light.range = 4f; m_light.color = m_onColor; m_light.intensity = 0f;
            }
            var hg = new GameObject("Pista (tinta)"); hg.transform.SetParent(transform, false);
            hg.transform.position = InkAimPoint + Vector3.up * 0.75f;
            m_hintText = hg.AddComponent<TextMeshPro>();
            var popups = FeelPopups.Instance; var fonts = UIFonts.Get();
            if (fonts && fonts.Body) m_hintText.font = fonts.Body; else if (popups && popups.Font) m_hintText.font = popups.Font;
            m_hintText.fontSize = 3.2f; m_hintText.alignment = TextAlignmentOptions.Center; m_hintText.textWrappingMode = TextWrappingModes.NoWrap;
            m_hintText.color = new Color(0.55f, 0.75f, 1f); LastFrame.GameFeel.UIJuice.Outline(m_hintText, 0.14f, new Color32(20, 14, 28, 255));
            m_hintText.rectTransform.sizeDelta = new Vector2(8f, 1.5f);
            var anim = hg.AddComponent<Febucci.TextAnimatorForUnity.TextMeshPro.TextAnimator_TMP>();
            if (UIJuice.Settings) anim.sharedSettings = UIJuice.Settings; else if (popups && popups.AnimatorSettings) anim.sharedSettings = popups.AnimatorSettings;
            anim.SetText(m_hint.Replace("<bounce>", "<bounce a=0.2>")); // 05/12: the full bounce scattered the letters next to the door
            hg.SetActive(false);
            m_hitFeedback = BuildFeedback();
            SetLit(0.18f); // Dim until hit
        }

        void Start() { var h = FindAnyObjectByType<LastFrame.Player.PlayerHealth>(); if (h) m_player = h.transform; }

        void Update()
        {
            if (IsHit) return;
            SetLit(0.18f + 0.22f * (Mathf.Sin(Time.time * 5f) * 0.5f + 0.5f)); // Blinks: "something to do here"
            if (!m_player || !m_hintText) return;
            Vector3 d = m_player.position - transform.position; d.y = 0f;
            bool near = d.sqrMagnitude < m_hintDistance * m_hintDistance;
            if (m_hintText.gameObject.activeSelf != near) m_hintText.gameObject.SetActive(near);
            var cam = Camera.main;
            if (near && cam) // Face the camera and float out of the wall toward it (it was cut by the wall)
            {
                m_hintText.transform.rotation = cam.transform.rotation;
                m_hintText.transform.position = InkAimPoint + Vector3.up * 0.8f - cam.transform.forward * 1.2f;
            }
        }

        public void TakeDamage(DamageInfo info)
        {
            if (IsHit) return;
            if (info.Type != DamageType.Ink) { ScreenToast.Show("Está muy alto: dispárale <wave>tinta</wave> con la pluma", new Color(0.55f, 0.75f, 1f)); return; }
            IsHit = true;
            SetLit(2.2f); // ON AIR
            if (m_light) m_light.intensity = 3f;
            if (m_hintText) m_hintText.gameObject.SetActive(false);
            m_hitFeedback.PlayFeedbacks(InkAimPoint, 1f);
            FeelPopups.Show("<bounce>¡AL AIRE!</bounce>", InkAimPoint + Vector3.up * 0.8f, m_onColor, 1.2f, 1.8f);
            OnAnyHit?.Invoke(this);
        }

        void SetLit(float k)
        {
            if (!m_mat) return;
            if (m_mat.HasProperty("_BaseColor")) m_mat.SetColor("_BaseColor", Color.Lerp(m_baseColor * 0.35f, m_onColor, Mathf.Clamp01(k)));
            if (m_hasEmission) { m_mat.EnableKeyword("_EMISSION"); m_mat.SetColor("_EmissionColor", m_onColor * k); }
            if (m_light && !IsHit) m_light.intensity = k * 1.2f;
        }

        MMF_Player BuildFeedback()
        {
            var go = new GameObject("Feel · ON AIR"); go.transform.SetParent(transform, false);
            var p = go.AddComponent<MMF_Player>();
            p.InitializationMode = MMFeedbacks.InitializationModes.Script; p.CanPlayWhileAlreadyPlaying = true;
            if (m_sign)
            {
                var s = (MMF_SquashAndStretch)p.AddFeedback(typeof(MMF_SquashAndStretch));
                s.SquashAndStretchTarget = m_sign.transform; s.AnimateScaleDuration = 0.25f; s.RemapCurveZero = 1f; s.RemapCurveOne = 1.35f;
            }
            var shake = (MMF_CameraShake)p.AddFeedback(typeof(MMF_CameraShake));
            shake.CameraShakeProperties = new MMCameraShakeProperties(0.25f, 1.5f, 30f);
            shake.Timing.TimescaleMode = TimescaleModes.Unscaled;
            p.Initialization();
            return p;
        }
    }
}
