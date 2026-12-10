using TMPro;
using UnityEngine;
using Senses2026;

namespace LastFrame.UI
{
    /// <summary>
    /// World-space eye icon above the player that shows how exposed she is:
    /// Hidden (total Senses stealth: crouch, darkness, stealth zones), Visible, or Detected (a Senses sentry, camera or chasing EnemyAI has spotted her).
    /// Place it on a World Space canvas parented to the player. Empty sprite slots fall back to color + label.
    /// </summary>
    public class StealthIndicator : MonoBehaviour
    {
        public enum Exposure { Hidden, Visible, Detected }

        [SerializeField] Stealth m_stealth;
        [SerializeField] UnityEngine.UI.Image m_icon;
        [SerializeField] TMP_Text m_label;
        [Tooltip("Optional editable StaminaRing in the hierarchy; auto-found in children or spawned at runtime if empty.")]
        [SerializeField] StaminaRing m_staminaRing; // Editable stamina ring reference
        [Tooltip("Index 0 = hidden, 1 = visible, 2 = detected.")]
        [SerializeField] Sprite[] m_sprites = new Sprite[3];
        [SerializeField] Color[] m_fallbackColors =
        {
            new Color32(0x66, 0x73, 0x6A, 0xFF), // hidden: verde humo
            new Color32(0xE2, 0xBD, 0x73, 0xFF), // visible: latón claro
            new Color32(0xD2, 0x63, 0x61, 0xFF), // detected: rojo apagado
        };
        [SerializeField] string[] m_fallbackTexts = { "OCULTA", "VISIBLE", "¡TE VEN!" };
        [Tooltip("Seconds between sentry checks (Detected state).")]
        [SerializeField] float m_detectionCheckInterval = 0.2f;
        [Tooltip("Total Senses stealth (0-1) from which the eye shows HIDDEN. With Ollie's setup (crouch 0.5, darkness up to 0.5) 0.55 means: crouching and out of the spotlights, or inside a stealth zone.")]
        [SerializeField, Range(0f, 1f)] float m_hiddenStealth = 0.55f;

        public Exposure Current { get; private set; } = (Exposure)(-1);

        Camera m_camera;
        float m_nextCheck;
        bool m_detected;
        Material m_onTop; // Copy of the UI material that ignores depth

        // Initializes the eye material and links or spawns the stamina ring.
        void Awake()
        {
            if (m_stealth == null) m_stealth = GetComponentInParent<Stealth>(); // Parent stealth
            DrawOnTop(); // Never hidden inside the furniture
            var ring = m_staminaRing != null ? m_staminaRing : GetComponentInChildren<StaminaRing>(true); // Existing editable ring
            if (ring == null) ring = gameObject.AddComponent<StaminaRing>(); // Fallback runtime ring
            ring.Init(m_icon, m_onTop); // 10/12: run stamina around the eye (or custom Edit Mode rect)
        }

        // The eye leans back with the sprite, so it sank into props and walls north of Ollie (08/12): its own material ignores depth.
        void DrawOnTop()
        {
            if (m_icon == null) return; // No icon
            m_onTop = new Material(m_icon.material); // Own copy: the shared UI material is not touched
            m_onTop.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always); // Always drawn
            m_icon.material = m_onTop; // Use it
        }

        // Frees the material copy.
        void OnDestroy()
        {
            if (m_onTop != null) Destroy(m_onTop); // No leak
        }

        void LateUpdate()
        {
            if (m_camera == null) m_camera = Camera.main;
            if (m_camera != null) transform.rotation = m_camera.transform.rotation; // billboard

            if (Time.time >= m_nextCheck)
            {
                m_nextCheck = Time.time + m_detectionCheckInterval;
                m_detected = AnySentryDetects();
            }

            // Hidden = total Senses stealth (crouch + darkness + stealth zones) high enough, not just crouching (fixed 28/11/2026).
            bool _hidden = m_stealth != null && m_stealth.ProvideTotalStealthBuff() >= m_hiddenStealth;
            Exposure _state = m_detected ? Exposure.Detected : (_hidden ? Exposure.Hidden : Exposure.Visible);
            if (_state != Current) Apply(_state);
        }

        void Apply(Exposure _state)
        {
            Current = _state;
            int _i = (int)_state;
            Sprite _sprite = m_sprites != null && _i < m_sprites.Length ? m_sprites[_i] : null;
            if (m_icon != null)
            {
                m_icon.sprite = _sprite;
                m_icon.color = _sprite != null ? Color.white : m_fallbackColors[_i];
            }
            if (m_label != null)
            {
                m_label.gameObject.SetActive(_sprite == null);
                m_label.text = m_fallbackTexts[_i];
            }
        }

        // Only sentries that see HER count (fixed 29/11/2026): a Senses camera "detects" any target (another guard, a prop),
        // which turned the eye red while nobody had seen Ollie. With a Senses on the sentry, it must see her own TargetSenses.
        bool AnySentryDetects()
        {
            if (m_target == null && m_stealth != null) m_target = m_stealth.GetComponent<TargetSenses>();
            foreach (MonoBehaviour _behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (!(_behaviour is ISentry _sentry) || !_behaviour.isActiveAndEnabled || !_sentry.SomethingWasDetected()) continue;
                var _senses = _behaviour.GetComponent<Senses>();
                if (_senses == null || m_target == null || _behaviour is LastFrame.Enemies.EnemyAI) return true; // EnemyAI: detected = chasing her
                if (LastFrame.Enemies.CameraAlarm.HidesFromCameras(m_target.GetComponent<LastFrame.Player.PlayerMovement>())) continue; // 09/12: crouched in the plants, cameras cannot see her
                if (_senses.DidSee(m_target, Mathf.Max(1, Mathf.RoundToInt(_sentry.RequiredAwarness())), out _, out _, out _)) return true; // Camera: sees her
            }
            return false;
        }

        TargetSenses m_target; // Ollie's Senses target
    }
}
