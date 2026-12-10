using LastFrame.Enemies; // EnemyAI, BossReplacement, CameraInkBlind
using LastFrame.GameFeel; // ScreenToast, FeelPopups, CinematicDirector
using TMPro; // TextMeshPro
using UnityEngine; // MonoBehaviour

namespace LastFrame.Level // Level pieces of Last Frame
{
    /// <summary>
    /// 05/12: the door of the boss arena (set 5). When it opens, the blockers are turned off (never destroyed) and the boss
    /// fight can start (BossMoveset reads IsOpen).
    /// 10/12: it opens with floor buttons instead of erasing every guard (that went against the stealth rank of the set).
    /// Five FloorButton (prefab PF_BotonPiso) near the guards' posts: red until Ollie steps on them, then green. One bulb
    /// per button over the door (PF_LucesReja, in place of the sign) counts them; the door opens when all are down and the camera next to it shuts
    /// down. Buttons placed in the scene are used as they are; if there are none, they are spawned at m_buttons.
    /// Empty button list and no buttons in the scene = old rule (erase every guard).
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
        [Header("Floor buttons (10/12)")]
        [Tooltip("World points where the floor buttons are spawned when the scene has none. Empty = erase every guard (old rule).")]
        [SerializeField] Vector3[] m_buttons = { new Vector3(-8.5f, 0f, 47.5f), new Vector3(1.5f, 0f, 44f), new Vector3(9.5f, 0f, 51f), new Vector3(9.79f, 0f, 36.34f), new Vector3(5f, 0f, 10.4f) }; // Near the guards' posts (the last one under the lamp by the truck)
        [Tooltip("Where the bulbs go, from the door (over the bars, where the sign was).")]
        [SerializeField] Vector3 m_lightsOffset = new Vector3(0f, 3.45f, -0.24f); // Over the door
        [SerializeField] string m_buttonToast = "Botones <b>{0}/{1}</b>"; // After each press
        [SerializeField] string m_buttonLockedToast = "Pisa los <b>{0}</b> botones del patio para abrir el archivo"; // At the shut door
        [Tooltip("Security cameras this close to the door shut down when it opens (0 = none).")]
        [SerializeField] float m_shutCamerasWithin = 6f; // The camera by the door
        static readonly Color k_buttonOn = new Color(0.3f, 0.85f, 0.38f); // Green: pressed
        const string k_buttonPrefab = "Level/PF_BotonPiso"; // Resources
        const string k_buttonsGroupPrefab = "Level/PF_BotonesSet5"; // Resources: editable button layout
        const string k_lightsPrefab = "Level/PF_LucesReja"; // Resources

        /// <summary>Ollie walked in and the door shut behind her (BossEntrance plays the boss entrance).</summary>
        public static event System.Action<BossGate> OnSealed;
        /// <summary>True once the door shut behind Ollie.</summary>
        public static bool IsSealed => s_instance && s_instance.m_sealed;
        bool m_sealed; // Shut behind her

        static BossGate s_instance; // The scene's gate (none = always open)
        /// <summary>True when there is no gate in the scene or it is open.</summary>
        public static bool IsOpen => !s_instance || s_instance.m_open;

        bool m_open; int m_left = -1; float m_nextCheck, m_nextLockedHint; Transform m_player; // State
        FloorButton[] m_floorButtons; GateLights m_lights; int m_pressedCount; // Floor buttons
        bool UsesButtons => m_floorButtons != null && m_floorButtons.Length > 0; // New rule

        /// <summary>Editor shortcut (F8 in the boss fight): opens the door at once.</summary>
        public static void ForceOpen()
        {
            if (!s_instance || s_instance.m_open) return; // Nothing to do
            if (s_instance.UsesButtons) foreach (var b in s_instance.m_floorButtons) if (b) b.Press(); // Every button down
            if (!s_instance.m_open) s_instance.Open(false); // Old rule
        }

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
            SetUpButtons(); // Floor buttons, if any
            if (UsesButtons) { m_left = m_floorButtons.Length; return; } // New rule
            m_left = CountGuards();
            if (m_left == 0) Open(false); else UpdateSign();
        }

        void Update()
        {
            if (m_open) { TrySeal(); return; }
            if (!UsesButtons && Time.time >= m_nextCheck) // Old rule: count the guards (the buttons call HandlePressed)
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
                    ScreenToast.Show(UsesButtons ? string.Format(m_buttonLockedToast, m_left) : string.Format(m_leftToast, m_left), m_color, 2.2f); // What opens it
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
            if (m_lights) m_lights.Seal(); // Bulbs go red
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
            if (m_sign) m_sign.text = string.Format(m_signFormat, m_left); // Guards left
        }

        // Takes the buttons of the scene, or spawns the editable layout prefab (or m_buttons fallback); puts the bulbs by the door and hides the sign.
        void SetUpButtons()
        {
            m_floorButtons = FindObjectsByType<FloorButton>(); // Placed by hand (or prefab already in scene)
            if (m_floorButtons.Length == 0) // None in scene: spawn from editable layout prefab or m_buttons
            {
                var layout = Resources.Load<GameObject>(k_buttonsGroupPrefab); // PF_BotonesSet5
                if (layout) // Editable prefab layout exists
                {
                    var group = Instantiate(layout, Vector3.zero, Quaternion.identity); // World-aligned root
                    group.name = "Botones de la reja (PF_BotonesSet5)"; // Readable root
                    m_floorButtons = group.GetComponentsInChildren<FloorButton>(); // Buttons inside prefab
                }
                else if (m_buttons != null && m_buttons.Length > 0) // Fallback: spawn from m_buttons points
                {
                    var prefab = Resources.Load<FloorButton>(k_buttonPrefab); // PF_BotonPiso
                    if (!prefab) { Debug.LogWarning("[BossGate] PF_BotonPiso missing in Resources/Level", this); return; } // Old rule then
                    m_floorButtons = new FloorButton[m_buttons.Length]; // One per point
                    var group = new GameObject("Botones de la reja (creados al dar Play)").transform; // At the scene root: the Inspector shows world positions
                    for (int i = 0; i < m_buttons.Length; i++) // Each point
                    {
                        m_floorButtons[i] = Instantiate(prefab, new Vector3(m_buttons[i].x, 0f, m_buttons[i].z), Quaternion.identity, group); // On the floor
                        m_floorButtons[i].name = "Boton " + (i + 1); // Readable
                    }
                }
            }
            if (!UsesButtons) return; // Old rule
            foreach (var b in m_floorButtons) b.OnPressed += HandlePressed; // Listen
            m_lights = GetComponentInChildren<GateLights>(true); // Existing lights placed by hand
            if (!m_lights) // Spawn bulbs over the door if not placed in scene
            {
                var lights = Resources.Load<GateLights>(k_lightsPrefab); // PF_LucesReja
                if (lights) { m_lights = Instantiate(lights, transform); m_lights.transform.localPosition = m_lightsOffset; m_lights.transform.localRotation = Quaternion.identity; } // Over the door
            }
            if (m_lights) { m_lights.SetCount(m_floorButtons.Length); m_lights.Show(0); } // One bulb per button
            if (m_sign) m_sign.gameObject.SetActive(false); // The bulbs count now
            var signBack = transform.Find("Letrero fondo"); if (signBack) signBack.gameObject.SetActive(false); // Its board too
        }

        // One button went down: bulb, feedback, and the last one opens the door.
        void HandlePressed(FloorButton button)
        {
            m_pressedCount++; m_left = m_floorButtons.Length - m_pressedCount; // Count
            if (m_lights) m_lights.Show(m_pressedCount); // One more bulb
            FeelPopups.Show("<bounce>¡Clic!</bounce>", button.transform.position + Vector3.up * 1.6f, k_buttonOn, 1.1f, 1.2f); // Feedback
            if (LastFrame.Audio.GameAudio.Instance) LastFrame.Audio.GameAudio.Instance.Play(LastFrame.Audio.SoundIds.UiClick, button.transform.position, 1f, 0.7f); // Clack
            Debug.Log($"[BossGate] {button.name} pressed ({m_pressedCount}/{m_floorButtons.Length})", this); // Console
            if (m_left == 0) { if (!m_open) Open(true); return; } // All green
            ScreenToast.Show(string.Format(m_buttonToast, m_pressedCount, m_floorButtons.Length), m_color, 2f); // Progress
        }

        // The camera by the door goes dark when it opens (she can walk in without being seen by it).
        void ShutCameras()
        {
            if (m_shutCamerasWithin <= 0f) return; // Off
            foreach (var cam in FindObjectsByType<CameraInkBlind>()) // Every security camera
            {
                Vector3 d = cam.transform.position - transform.position; d.y = 0f; // Flat distance
                if (d.sqrMagnitude <= m_shutCamerasWithin * m_shutCamerasWithin) cam.ShutDown(); // Near the door
            }
        }

        void Open(bool show)
        {
            m_open = true;
            if (m_blockers != null) foreach (var b in m_blockers) if (b) b.SetActive(false);
            if (m_sign) m_sign.text = "<color=#7CFF8A>ABIERTO</color>";
            if (m_lights) m_lights.Show(int.MaxValue); // Every bulb green
            if (UsesButtons) ShutCameras(); // The door camera goes dark
            if (!show) return;
            ScreenToast.Show(m_openToast, m_color, 3f);
            FeelPopups.Show("<bounce>¡Abierto!</bounce>", transform.position + Vector3.up * 2.5f, m_color, 1.3f, 2f);
            if (GameFeelDirector.Instance) GameFeelDirector.Instance.BossImpact(transform.position, false);
            Debug.Log(UsesButtons ? "[BossGate] every button pressed: the arena is open" : "[BossGate] every guard erased: the arena is open", this); // Console
        }
    }
}
