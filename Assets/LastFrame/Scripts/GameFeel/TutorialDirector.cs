using System.Collections; // Coroutines
using LastFrame.Collectibles; // WeaponPickup
using LastFrame.Enemies; // EnemyAI
using LastFrame.Player; // PlayerHealth
using LastFrame.Weapons; // WeaponId, CorrectorMelee
using UnityEngine; // MonoBehaviour

namespace LastFrame.GameFeel // Game feel (Feel) of Last Frame
{
    /// <summary>
    /// Tutorial of set 1 (05/12). Ollie starts unarmed: first hints teach moving, running and crouching;
    /// picking up the corrector shows a splash and a Cinemachine shot of the guard watching cartoons from behind
    /// ("approach from behind, crouched, unseen, then click"); the pen pickup explains shooting and Q.
    /// Uses the CinematicDirector (pause, bars, shots) and FeelPopups (floating hints).
    /// </summary>
    public class TutorialDirector : MonoBehaviour // Set 1 tutorial
    {
        [Tooltip("Enemy shown in the stealth takedown shot. Empty = the enemy whose name contains the text below.")]
        [SerializeField] EnemyAI m_stealthTarget; // Guard on the sofa
        [SerializeField] string m_stealthTargetName = "Guardia viendo dibujos"; // Fallback search
        [SerializeField] Color m_hintColor = new Color(1f, 0.95f, 0.8f); // Paper white
        [SerializeField] Color m_goodColor = new Color(1f, 0.86f, 0.35f); // Warm yellow

        Transform m_player; // Ollie
        bool m_firstTakedownDone; // Congratulate once
        bool m_boxHintShown; // Boxes hint once

        void Awake()
        {
            var health = FindAnyObjectByType<PlayerHealth>(); // Ollie
            if (health) m_player = health.transform;
            if (!m_stealthTarget) // Find the sofa guard by name
                foreach (var e in FindObjectsByType<EnemyAI>(FindObjectsInactive.Exclude))
                    if (e.name.Contains(m_stealthTargetName)) { m_stealthTarget = e; break; }
        }

        void OnEnable()
        {
            WeaponPickup.OnAnyWeaponPicked += HandleWeapon; // Unlock sequences
            LastFrame.Level.SetDoor.ExtraLockReason = MissingWeapon; // The exit needs both weapons
            InkBreakable.OnAnyBroken += HandleBoxes; // Path opened
            InkTarget.OnAnyHit += HandleSign; // Exit opened
            CorrectorMelee.OnTakedown += HandleTakedown; // Praise the first one
        }

        void OnDisable()
        {
            WeaponPickup.OnAnyWeaponPicked -= HandleWeapon;
            if (LastFrame.Level.SetDoor.ExtraLockReason == (System.Func<string>)MissingWeapon) LastFrame.Level.SetDoor.ExtraLockReason = null;
            InkBreakable.OnAnyBroken -= HandleBoxes;
            InkTarget.OnAnyHit -= HandleSign;
            CorrectorMelee.OnTakedown -= HandleTakedown;
        }

        IEnumerator Start()
        {
            yield return new WaitForSeconds(1.2f); // Let the set settle
            Hint(KeyIcons.Wasd + "  para moverte"); // Move
            yield return new WaitForSeconds(3.2f);
            Hint(KeyIcons.Shift + "  para correr"); // Run
            yield return new WaitForSeconds(3.2f);
            yield return TeachCrouch("Agáchate para que no te vean", 8f); // Crouch
            Hint("Busca algo con qué defenderte..."); // Find the corrector
        }

        // Shows the crouch keys until she crouches (08/12: the timed hint was easy to miss and did not say how each key works).
        IEnumerator TeachCrouch(string reason, float maxSeconds)
        {
            string text = reason + "\n" + KeyIcons.C + " pulsa una vez   o   " + KeyIcons.Space + " mantén"; // C toggles, Space holds
            var movement = m_player ? m_player.GetComponent<PlayerMovement>() : null; // To know when she does it
            float start = Time.time; // Start
            while (Time.time - start < maxSeconds)
            {
                Hint(text); // Keeps it on screen
                yield return new WaitForSeconds(0.5f); // Checks twice per second
                if (Time.time - start > 2.5f && movement && movement.IsCrouching) yield break; // Learned
            }
        }

        // ---------- Weapons ----------

        void HandleWeapon(WeaponPickup pickup)
        {
            StopAllCoroutines(); // The hints still running are old (two crouch hints at once kept popping up)
            if (pickup.Weapon == WeaponId.Corrector) CinematicDirector.Play(CorrectorSequence()); // Stealth lesson
            else CinematicDirector.Play(PenSequence()); // Shooting lesson
        }

        IEnumerator CorrectorSequence()
        {
            var cine = CinematicDirector.Instance; // Building blocks
            yield return cine.WeaponSplash(true, "<bounce>¡Corrector desbloqueado!</bounce>", "Borra a los enemigos... por la espalda", 2f); // Card
            if (m_stealthTarget)
            {
                Transform t = m_stealthTarget.transform; // The guard
                Vector3 look = t.position + Vector3.up * 0.9f; // Its back
                Vector3 cam = t.position - t.forward * 5.5f + Vector3.up * 3.6f + t.right * 1.5f; // Over the shoulder, behind it
                yield return cine.Shot(cam, look, "<wave>Acércate por detrás</wave>, agachado y sin que te vea", 2.6f); // From behind
                cine.ShowCaption("Luego <bounce>clic izquierdo</bounce> para borrarlo"); // How to strike
                yield return cine.Hold(2.2f);
                cine.HideCaption();
                cine.ShowCaption("De frente necesitas <shake>dos golpes</shake>"); // Rule (08/12)
                yield return cine.Hold(2f);
                cine.HideCaption();
            }
            yield return cine.ReturnToPlayer(); // Back to Ollie
            StartCoroutine(TeachCrouch("Agáchate y acércate por detrás", 12f)); // Right when she needs it
        }

        IEnumerator PenSequence()
        {
            var cine = CinematicDirector.Instance; // Building blocks
            yield return cine.WeaponSplash(false, "<bounce>¡Pluma desbloqueada!</bounce>", "Clic izquierdo dispara tinta · <wave>Q</wave> cambia de arma", 2.4f); // Card
            cine.ShowCaption("La tinta se acaba: busca <wave>tinteros</wave> en el set"); // Ammo
            yield return cine.Hold(2.2f);
            cine.HideCaption();
        }

        // ---------- Gates ----------

        static string MissingWeapon()
        {
            if (!WeaponUnlocks.IsUnlocked(WeaponId.Corrector)) return "<shake>Te falta el corrector</shake>";
            if (!WeaponUnlocks.IsUnlocked(WeaponId.Pen)) return "<shake>Te falta la pluma</shake>";
            if (!InkTarget.AllHit()) return "<shake>Dispárale tinta al letrero ON AIR</shake>"; // 05/12: the sign opens the exit
            return null; // Both found
        }

        void HandleBoxes(InkBreakable box)
        {
            if (InkTarget.AllHit()) Hint("<bounce>¡Camino libre!</bounce>", m_goodColor);
            else Hint("<bounce>¡Camino libre!</bounce>  Ahora dispárale <wave>tinta</wave> al letrero <color=#FF5A4A>ON AIR</color>", m_goodColor);
        }

        void HandleSign(InkTarget sign)
        {
            string missing = MissingWeapon();
            Hint(missing == null ? "<bounce>¡La salida se abrió!</bounce>" : "<bounce>¡Al aire!</bounce>  " + missing, m_goodColor);
        }

        // Near the exit for the first time (05/12, second pass): show with the camera how to get out —
        // break the boxes with the corrector, hit the ON AIR sign with ink, and refill at the endless inkwell.
        void Update()
        {
            if (m_boxHintShown || !m_player) return;
            foreach (var b in FindObjectsByType<InkBreakable>())
            {
                if (b.IsBroken) continue;
                Vector3 d = b.transform.position - m_player.position; d.y = 0f;
                if (d.sqrMagnitude > 49f) continue;
                if (!CanSee(b)) continue; // In the next room, behind a wall
                m_boxHintShown = true;
                CinematicDirector.Play(ExitLesson(b));
                return;
            }
        }

        // True if there is no wall between Ollie and the boxes.
        bool CanSee(InkBreakable box)
        {
            Vector3 up = Vector3.up * 2f; // Above the furniture
            return !Physics.Linecast(m_player.position + up, box.transform.position + up, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) || hit.transform.GetComponentInParent<InkBreakable>(); // Free, or only boxes
        }

        IEnumerator ExitLesson(InkBreakable box)
        {
            var cine = CinematicDirector.Instance;
            if (!cine) yield break;
            string boxes = box.Needs == InkBreakable.BreakWith.Ink ? "Rompe las cajas con <wave>tinta</wave>" : "Rompe las cajas a golpes con el <wave>corrector</wave>";
            yield return cine.ShotOf(box.transform.position, boxes + "\n<size=75%>Clic izquierdo · Q cambia de arma</size>", 2.4f, 0.75f, 40f, 0.6f);
            InkTarget sign = null; foreach (var t in FindObjectsByType<InkTarget>()) if (!t.IsHit) { sign = t; break; }
            if (sign)
            {
                Vector3 p = sign.InkAimPoint; // The sign
                Vector3 toRoom = box.transform.position - p; toRoom.y = 0f; toRoom = toRoom.sqrMagnitude > 0.01f ? toRoom.normalized : Vector3.back;
                Vector3 cam = p + toRoom * 5f + Vector3.up * 0.8f; // From the room, looking up at the sign
                yield return cine.Shot(cam, p, "Luego dispárale <wave>tinta</wave> al letrero <color=#FF5A4A>ON AIR</color>\n<size=75%>Así se abre la puerta</size>", 2.8f);
            }
            LastFrame.Collectibles.InkPickup well = null; float best = float.MaxValue;
            foreach (var w in FindObjectsByType<LastFrame.Collectibles.InkPickup>())
            {
                float dist = (w.transform.position - box.transform.position).sqrMagnitude;
                if (dist < best && dist < 144f) { best = dist; well = w; }
            }
            if (well) yield return cine.ShotOf(well.transform.position, "<bounce>Tintero sin fondo</bounce>: pulsa " + KeyIcons.E + " para recargar\n<size=75%>Vuelve las veces que quieras</size>", 2.4f, 0.6f, 45f, 0.4f);
            yield return cine.ReturnToPlayer();
        }

        // ---------- Praise ----------

        void HandleTakedown(Transform target, Vector3 point)
        {
            if (m_firstTakedownDone) return; // Once
            m_firstTakedownDone = true;
            StartCoroutine(Praise()); // After the hit-stop
        }

        IEnumerator Praise()
        {
            yield return new WaitForSecondsRealtime(0.7f); // After "¡Borrado!"
            Hint("<bounce>¡Así se hace!</bounce>", m_goodColor); // Well done
        }

        void Hint(string text) => Hint(text, m_hintColor);

        void Hint(string text, Color color)
        {
            ScreenToast.Show(text, color, 3f); // Big on the screen (05/12: floating hints were too small)
        }
    }
}
