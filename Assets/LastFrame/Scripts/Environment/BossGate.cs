using LastFrame.Enemies; // EnemyAI, BossReplacement
using LastFrame.GameFeel; // ScreenToast, FeelPopups, CinematicDirector
using TMPro; // TextMeshPro
using UnityEngine; // MonoBehaviour

namespace LastFrame.Level // Level pieces of Last Frame
{
    /// <summary>
    /// 05/12: the door of the boss arena (set 5). It stays shut until every guard of the set is erased, so the fight is
    /// only Ollie against El Reemplazo. A sign over it counts the guards left; each erase shows a toast. When it opens,
    /// the blockers are turned off (never destroyed) and the boss fight can start (BossMoveset reads IsOpen).
    /// </summary>
    public class BossGate : MonoBehaviour // Boss arena door
    {
        [Tooltip("Turned off when the door opens (bars, collider, NavMeshObstacle). Empty = child Bloqueo.")]
        [SerializeField] GameObject[] m_blockers; // What closes the way
        [Tooltip("Sign over the door (empty = child Letrero).")]
        [SerializeField] TextMeshPro m_sign; // Guards left
        [SerializeField] string m_signFormat = "Borra a los guardias\n<size=140%>{0}</size>"; // {0} = guards left
        [SerializeField] string m_leftToast = "Quedan <b>{0}</b> guardias para abrir el archivo"; // After each erase
        [SerializeField] string m_openToast = "<bounce>¡El archivo se abrió!</bounce> El Reemplazo te espera"; // Open
        [SerializeField] float m_lockedHintDistance = 4f; // Toast when Ollie walks up to the shut door
        [SerializeField] Color m_color = new Color(1f, 0.75f, 0.35f); // Warm
        [Header("Close behind Ollie (05/12)")]
        [Tooltip("Once open, the door slams shut again when Ollie is this far inside the arena (0 = never).")]
        [SerializeField] float m_closeWhenInside = 2.6f; // Meters past the door
        [Tooltip("World direction that points into the arena.")]
        [SerializeField] Vector3 m_inside = Vector3.forward; // Set 5: north
        [SerializeField] string m_closedSign = "<color=#FF6B5B>CERRADO</color>"; // Sign once sealed

        /// <summary>Ollie walked in and the door shut behind her (BossEntrance plays the boss entrance).</summary>
        public static event System.Action<BossGate> OnSealed;
        /// <summary>True once the door shut behind Ollie.</summary>
        public static bool IsSealed => s_instance && s_instance.m_sealed;
        bool m_sealed; // Shut behind her

        static BossGate s_instance; // The scene's gate (none = always open)
        /// <summary>True when there is no gate in the scene or it is open.</summary>
        public static bool IsOpen => !s_instance || s_instance.m_open;

        bool m_open; int m_left = -1; float m_nextCheck, m_nextLockedHint; Transform m_player; // State

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_instance = null; OnSealed = null; }

        void Awake()
        {
            s_instance = this;
            if (m_blockers == null || m_blockers.Length == 0) { var b = transform.Find("Bloqueo"); if (b) m_blockers = new[] { b.gameObject }; }
            if (!m_sign) { var s = transform.Find("Letrero"); if (s) m_sign = s.GetComponent<TextMeshPro>(); }
        }

        void OnDestroy() { if (s_instance == this) s_instance = null; }

        void Start()
        {
            var h = FindAnyObjectByType<LastFrame.Player.PlayerHealth>(); if (h) m_player = h.transform;
            m_left = CountGuards();
            if (m_left == 0) Open(false); else UpdateSign();
        }

        void Update()
        {
            if (m_open) { TrySeal(); return; }
            if (Time.time >= m_nextCheck)
            {
                m_nextCheck = Time.time + 0.25f;
                int left = CountGuards();
                if (left != m_left)
                {
                    m_left = left;
                    if (left == 0) { Open(true); return; }
                    UpdateSign();
                    ScreenToast.Show(string.Format(m_leftToast, left), m_color, 2.2f);
                }
            }
            if (m_player && Time.time >= m_nextLockedHint) // She walks up to the shut door
            {
                Vector3 d = m_player.position - transform.position; d.y = 0f;
                if (d.sqrMagnitude < m_lockedHintDistance * m_lockedHintDistance)
                {
                    m_nextLockedHint = Time.time + 6f;
                    ScreenToast.Show(string.Format(m_leftToast, m_left), m_color, 2.2f);
                }
            }
        }

        // Open and Ollie is well inside: bars down again, the fight is only hers now.
        void TrySeal()
        {
            if (m_sealed || m_closeWhenInside <= 0f || !m_player) return;
            if (Vector3.Dot(m_player.position - transform.position, m_inside.normalized) < m_closeWhenInside) return;
            m_sealed = true;
            if (m_blockers != null) foreach (var b in m_blockers) if (b) b.SetActive(true);
            if (m_sign) m_sign.text = m_closedSign;
            FeelPopups.Show("<shake>¡CLANG!</shake>", transform.position + Vector3.up * 2.5f, new Color(1f, 0.45f, 0.35f), 1.4f, 1.6f);
            if (GameFeelDirector.Instance) GameFeelDirector.Instance.BossImpact(transform.position, false);
            if (LastFrame.Audio.GameAudio.Instance) LastFrame.Audio.GameAudio.Instance.Play(LastFrame.Audio.SoundIds.DoorLocked, transform.position, 1f, 0.7f);
            Debug.Log("[BossGate] Ollie is inside: the door shut behind her", this);
            OnSealed?.Invoke(this);
        }

        // Living enemies that are not the boss.
        static int CountGuards()
        {
            int n = 0;
            foreach (var e in FindObjectsByType<EnemyAI>()) if (!(e is BossReplacement) && e.State != EnemyState.Dead && e.isActiveAndEnabled) n++;
            return n;
        }

        void UpdateSign()
        {
            if (m_sign) m_sign.text = string.Format(m_signFormat, m_left);
        }

        void Open(bool show)
        {
            m_open = true;
            if (m_blockers != null) foreach (var b in m_blockers) if (b) b.SetActive(false);
            if (m_sign) m_sign.text = "<color=#7CFF8A>ABIERTO</color>";
            if (!show) return;
            ScreenToast.Show(m_openToast, m_color, 3f);
            FeelPopups.Show("<bounce>¡Abierto!</bounce>", transform.position + Vector3.up * 2.5f, m_color, 1.3f, 2f);
            if (GameFeelDirector.Instance) GameFeelDirector.Instance.BossImpact(transform.position, false);
            Debug.Log("[BossGate] every guard erased: the arena is open", this);
        }
    }
}
