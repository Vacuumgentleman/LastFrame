using System; // Action
using LastFrame.Core; // IDamageable, DamageInfo
using MoreMountains.Feedbacks; // MMF_Player
using UnityEngine; // MonoBehaviour
using UnityEngine.AI; // NavMeshObstacle

namespace LastFrame.GameFeel // Game feel (Feel) of Last Frame
{
    /// <summary>
    /// A stack of boxes that blocks the way until Ollie breaks it (05/12, tutorial of set 1).
    /// First version: only ink broke it. Second pass: each stack says what breaks it (ink, corrector or both);
    /// in set 1 the boxes are broken with the corrector and the ON AIR sign is hit with ink.
    /// Breaking it shakes the camera (Feel), bursts the boxes and frees the path; the object stays in the scene, only hidden.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class InkBreakable : MonoBehaviour, IDamageable // Breakable obstacle
    {
        public enum BreakWith { Ink, Corrector, Any } // What breaks it

        [SerializeField] BreakWith m_breakWith = BreakWith.Ink; // Set 1 boxes: Corrector (second pass)
        [SerializeField, Min(1)] int m_hits = 1; // Hits needed
        [SerializeField] Transform m_visual; // What wobbles and disappears (empty = first child)
        [Tooltip("05/12: optional pickup left where the stack breaks (heart, ink...).")]
        [SerializeField] GameObject m_dropOnBreak; // PF_Pickup_Heart / PF_Pickup_Ink

        public bool IsBroken { get; private set; } // True once broken
        public BreakWith Needs => m_breakWith; // Read by the tutorial hints
        public static event Action<InkBreakable> OnAnyBroken; // Tutorial, sound

        MMF_Player m_hitFeedback, m_breakFeedback; // Feel

        void Awake()
        {
            if (!m_visual && transform.childCount > 0) m_visual = transform.GetChild(0);
            m_hitFeedback = Build("Feel · Box hit", false);
            m_breakFeedback = Build("Feel · Box break", true);
        }

        bool Accepts(DamageType type) => m_breakWith == BreakWith.Any || (m_breakWith == BreakWith.Ink ? type == DamageType.Ink : type == DamageType.Corrector);

        public void TakeDamage(DamageInfo info)
        {
            if (IsBroken) return;
            if (!Accepts(info.Type)) // Wrong tool: wobble a little and say which one works
            {
                m_hitFeedback.PlayFeedbacks(transform.position, 0.5f);
                ScreenToast.Show(m_breakWith == BreakWith.Ink ? "Estas cajas se rompen con <wave>tinta</wave>" : "Las cajas se rompen a golpes: <wave>corrector</wave> (Q cambia de arma)", new Color(1f, 0.6f, 0.4f));
                return;
            }
            m_hits--;
            if (m_hits > 0) { m_hitFeedback.PlayFeedbacks(transform.position, 1f); return; }
            Break();
        }

        /// <summary>Breaks it whatever hit it (the boss charging into it, scripted events).</summary>
        public void Smash() { if (!IsBroken) Break(); }

        void Break()
        {
            IsBroken = true;
            if (m_dropOnBreak) Instantiate(m_dropOnBreak, new Vector3(transform.position.x, 0f, transform.position.z), Quaternion.identity); // Reward inside
            m_breakFeedback.PlayFeedbacks(transform.position, 1f);
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false; // Path free
            var obstacle = GetComponent<NavMeshObstacle>(); if (obstacle) obstacle.enabled = false;
            FeelPopups.Show("<bounce>¡Crash!</bounce>", transform.position + Vector3.up * 2f, new Color(0.55f, 0.75f, 1f), 1.1f, 1.6f);
            Invoke(nameof(Hide), 0.22f); // After the squash
            OnAnyBroken?.Invoke(this);
        }

        void Hide() { if (m_visual) m_visual.gameObject.SetActive(false); }

        MMF_Player Build(string name, bool big)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var p = go.AddComponent<MMF_Player>();
            p.InitializationMode = MMFeedbacks.InitializationModes.Script; p.CanPlayWhileAlreadyPlaying = true;
            if (m_visual)
            {
                var s = (MMF_SquashAndStretch)p.AddFeedback(typeof(MMF_SquashAndStretch));
                s.SquashAndStretchTarget = m_visual; s.AnimateScaleDuration = big ? 0.22f : 0.18f;
                s.RemapCurveZero = 1f; s.RemapCurveOne = big ? 1.5f : 1.2f;
            }
            var shake = (MMF_CameraShake)p.AddFeedback(typeof(MMF_CameraShake));
            shake.CameraShakeProperties = new MMCameraShakeProperties(big ? 0.3f : 0.12f, big ? 2f : 0.8f, 30f);
            shake.Timing.TimescaleMode = TimescaleModes.Unscaled;
            p.Initialization();
            return p;
        }
    }
}
