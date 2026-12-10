using Febucci.TextAnimatorForUnity.TextMeshPro; // TextAnimator_TMP
using LastFrame.Core; // IAlertable, GameplayLock
using LastFrame.Enemies; // EnemyAI, BossReplacement, EnemyState
using LastFrame.Player; // PlayerMovement
using LastFrame.Weapons; // WeaponSwitcher, CorrectorMelee
using TMPro; // TextMeshPro
using UnityEngine; // MonoBehaviour

namespace LastFrame.GameFeel // Game feel (Feel) of Last Frame
{
    /// <summary>
    /// World hints that stay while they are true (05/12):
    /// - Stealth takedown: with the corrector in hand, an unalerted enemy close by with its back to Ollie shows
    ///   the mouse and "¡Borrar!" (crouched) or "Agáchate" and its keys (standing) above its head. A stunned boss shows "¡Clic!" too.
    /// - Sleeping guards: "z z z" floats above the guard watching cartoons while it has not noticed Ollie.
    /// Added at runtime by the GameFeelDirector; uses the popups' font and Text Animator settings.
    /// </summary>
    public class WorldHints : MonoBehaviour // Persistent world texts
    {
        [SerializeField] float m_takedownRange = 3.4f; // Meters to show the takedown hint
        [SerializeField] float m_backAngle = 120f; // Same rule as the corrector
        [SerializeField] string m_sleeperName = "viendo dibujos"; // Guards that get the z z z

        Transform m_player; // Ollie
        PlayerMovement m_movement; // Crouch
        WeaponSwitcher m_switcher; // Weapon in hand
        TextMeshPro m_hint; TextAnimator_TMP m_hintAnim; string m_hintText; Transform m_hintTarget; // Takedown hint
        TextMeshPro m_zzz; TextAnimator_TMP m_zzzAnim; EnemyAI m_sleeper; bool m_zzzShown; // Sleeping guard
        Camera m_cam; // For billboarding

        void Start()
        {
            var health = FindAnyObjectByType<PlayerHealth>(); // Ollie
            if (health) { m_player = health.transform; m_movement = health.GetComponent<PlayerMovement>(); m_switcher = health.GetComponent<WeaponSwitcher>(); }
            m_hint = NewText("Hint · Takedown", 4f, out m_hintAnim);
            m_zzz = NewText("Hint · Zzz", 4f, out m_zzzAnim);
            foreach (var e in FindObjectsByType<EnemyAI>()) if (e.name.Contains(m_sleeperName)) { m_sleeper = e; break; }
            if (m_sleeper) { m_zzzAnim.SetText("<wave a=0.6 f=0.6>z <size=80%>z</size> <size=60%>z</size></wave>"); m_zzz.color = new Color(0.75f, 0.85f, 1f); }
        }

        TextMeshPro NewText(string name, float size, out TextAnimator_TMP anim)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var tmp = go.AddComponent<TextMeshPro>();
            var popups = FeelPopups.Instance;
            if (popups && popups.Font) tmp.font = popups.Font;
            tmp.fontSize = size; tmp.alignment = TextAlignmentOptions.Center; tmp.textWrappingMode = TextWrappingModes.NoWrap;
            LastFrame.GameFeel.UIJuice.Outline(tmp, 0.22f, new Color32(26, 20, 34, 255)); tmp.sortingOrder = 49;
            tmp.rectTransform.sizeDelta = new Vector2(10f, 2f);
            anim = go.AddComponent<TextAnimator_TMP>();
            if (popups && popups.AnimatorSettings) anim.sharedSettings = popups.AnimatorSettings;
            go.SetActive(false);
            return tmp;
        }

        void LateUpdate()
        {
            if (!m_cam) m_cam = Camera.main;
            UpdateTakedownHint();
            UpdateZzz();
        }

        void UpdateTakedownHint()
        {
            Transform target = null; bool ready = false;
            bool armed = m_switcher && m_switcher.Current is CorrectorMelee; // Corrector in hand
            if (armed && m_player && !GameplayLock.IsLocked)
            {
                float best = m_takedownRange * m_takedownRange;
                foreach (var e in FindObjectsByType<EnemyAI>())
                {
                    if (!e || e.State == EnemyState.Dead) continue;
                    Vector3 toOllie = m_player.position - e.transform.position; toOllie.y = 0f;
                    float d = toOllie.sqrMagnitude; if (d > best) continue;
                    bool stunnedBoss = e is BossReplacement boss && boss.IsOpen;
                    bool behind = Vector3.Angle(e.transform.forward, toOllie) > m_backAngle;
                    bool alerted = e is IAlertable a && a.IsAlerted;
                    if (!stunnedBoss && (!behind || alerted)) continue; // Not a takedown chance
                    best = d; target = e.transform; ready = stunnedBoss || (m_movement && m_movement.IsCrouching);
                }
            }
            m_hintTarget = target; // Whose head it is on
            if (!target) { if (m_hint.gameObject.activeSelf) m_hint.gameObject.SetActive(false); m_hintText = null; return; }
            bool close = !ready || ((CorrectorMelee)m_switcher.Current).Reaches(target); // The swing would hit (08/12: it said "erase" from too far)
            string text = !close ? "Acércate más" : ready ? KeyIcons.Click + (target.GetComponent<BossReplacement>() ? " ¡Pégale!" : " ¡Borrar!") : "Agáchate\n" + KeyIcons.C + " o " + KeyIcons.Space;
            if (!m_hint.gameObject.activeSelf) m_hint.gameObject.SetActive(true);
            if (text != m_hintText) { m_hintText = text; m_hintAnim.SetText(text); m_hint.color = ready && close ? new Color(0.55f, 1f, 0.6f) : new Color(1f, 0.86f, 0.35f); }
            m_hint.transform.position = target.position + Vector3.up * 2.7f;
            if (m_cam) m_hint.transform.rotation = m_cam.transform.rotation;
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.06f; m_hint.transform.localScale = Vector3.one * pulse;
        }

        void UpdateZzz()
        {
            bool show = m_sleeper && m_hintTarget != m_sleeper.transform && m_sleeper.State == EnemyState.Patrol && !(m_sleeper is IAlertable a && a.IsAlerted); // Calm
            if (show != m_zzzShown) { m_zzzShown = show; m_zzz.gameObject.SetActive(show); }
            if (!show) return;
            float t = Time.time * 0.5f % 1f; // Drift up and restart
            m_zzz.transform.position = m_sleeper.transform.position + new Vector3(0.5f, 2.4f + t * 0.6f, 0f);
            if (m_cam) m_zzz.transform.rotation = m_cam.transform.rotation;
            m_zzz.transform.localScale = Vector3.one;
            var c = m_zzz.color; c.a = Mathf.Sin(t * Mathf.PI); m_zzz.color = c; // Fade in and out
        }
    }
}
