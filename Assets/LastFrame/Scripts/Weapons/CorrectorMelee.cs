using System; // Action delegates for events
using LastFrame.Core; // IDamageable, IAlertable, DamageInfo
using LastFrame.Enemies; // BossReplacement (stunned boss)
using LastFrame.Player; // PlayerMovement (crouching)
using UnityEngine; // Physics, Vector3

namespace LastFrame.Weapons // Weapon scripts of Last Frame
{
    /// <summary>Why a corrector swing did not erase anyone.</summary>
    public enum MeleeMissReason { Nothing, NotFromBehind, NotCrouched, Seen } // Air swing or a rule broken

    /// <summary>
    /// Ollie's correction fluid: a stealth takedown (team decision 05/12).
    /// It only erases an enemy from behind (more than 120 degrees from its front), crouched and without being seen.
    /// Any other hit on a guard (seen, from the front or standing) needs two: the first one freezes it, the second one erases it (Daniel, 08/12).
    /// All of them are silent. With m_openHitsToErase = 0 those hits do nothing and the game tells her why (rule of 05/12).
    /// The boss can also be hit while it is stunned watching a memory (it is not looking at her).
    /// The old rule (one hit kills from any side, team decision 26/11) stays behind m_requireStealth.
    /// </summary>
    public class CorrectorMelee : Weapon // Melee weapon (OOP: inherits Weapon)
    {
        [SerializeField] float m_range = 1.3f; // Reach in meters
        [SerializeField] float m_frontAngle = 70f; // Half-angle of the hit cone in front of Ollie
        [SerializeField] float m_backstabAngle = 120f; // GDD: more than 120 degrees from the enemy's front
        [Tooltip("Team decision 05/12: only a stealth hit (behind, crouched, unseen) erases. Untick for the old rule: every hit erases.")]
        [SerializeField] bool m_requireStealth = true; // Stealth takedown only
        [Tooltip("Ollie must be crouched for the takedown.")]
        [SerializeField] bool m_requireCrouch = true; // GDD stealth: sneaking
        [Tooltip("Hits that erase a guard without stealth (seen, from the front or standing). 0 = they do nothing (rule of 05/12).")]
        [SerializeField] int m_openHitsToErase = 2; // Last resort when she is discovered
        [SerializeField] float m_staggerTime = 1f; // Seconds a guard stays frozen after a hit that does not erase it
        [SerializeField] int m_damage = 1; // Damage points (boss health)
        [SerializeField] LayerMask m_hitLayers = ~0; // What can be hit

        readonly Collider[] m_hits = new Collider[16]; // Reused buffer, no garbage

        public override WeaponId Id => WeaponId.Corrector; // Unlock id
        public bool LastWasBackstab { get; private set; } // For feedback / debug

        /// <summary>A stealth takedown landed (target, hit point). Feedback: hit-stop, slow motion, ink.</summary>
        public static event Action<Transform, Vector3> OnTakedown; // Erased from behind
        /// <summary>The swing hit nothing useful (target or null, reason). Feedback and tutorial hints.</summary>
        public static event Action<Transform, MeleeMissReason> OnMiss; // Air swing or rule broken

        // Ollie: the object with the WeaponSwitcher. transform.root fails when Ollie is inside a scene folder (e.g. "--- Gameplay ---").
        Transform Owner { get { var s = GetComponentInParent<WeaponSwitcher>(); return s ? s.transform : transform.root; } } // Player root

        // Finds the closest target in front and erases it if the stealth rule is met.
        protected override bool PerformAttack()
        {
            Transform owner = Owner; // Ollie (not the scene root)
            Vector3 center = owner.position + Vector3.up * 0.9f + owner.forward * (m_range * 0.5f); // Sphere in front of Ollie
            int count = Physics.OverlapSphereNonAlloc(center, m_range, m_hits, m_hitLayers, QueryTriggerInteraction.Ignore); // Nearby colliders
            IDamageable best = null; // Closest valid target
            Transform bestTransform = null; // Its transform
            float bestDistance = float.MaxValue; // Its distance
            for (int i = 0; i < count; i++) // Check every collider
            {
                if (m_hits[i].transform.IsChildOf(owner)) continue; // Skip Ollie
                var target = m_hits[i].GetComponentInParent<IDamageable>(); // Damageable on it or its parents
                if (target == null) continue; // Not hittable
                Transform t = ((Component)target).transform; // Target transform
                Vector3 toTarget = t.position - owner.position; // Direction to the target
                toTarget.y = 0f; // Flat
                if (Vector3.Angle(owner.forward, toTarget) > m_frontAngle) continue; // Not in front of Ollie
                float d = toTarget.magnitude; // Distance
                if (d < bestDistance) { bestDistance = d; best = target; bestTransform = t; } // Keep the closest
            }
            LastWasBackstab = false; // Until proven
            if (best == null) { OnMiss?.Invoke(null, MeleeMissReason.Nothing); return true; } // Swing in the air still uses the cooldown

            if (!(best is IAlertable)) // Props and obstacles (boxes): no stealth rules, they decide what a hit does
            {
                best.TakeDamage(new DamageInfo { Type = DamageType.Corrector, Amount = m_damage, Silent = true, HitPoint = bestTransform.position, Origin = owner.position, Source = owner.gameObject });
                return true; // Swing done
            }

            Vector3 toOllie = owner.position - bestTransform.position; // From the enemy to Ollie
            toOllie.y = 0f; // Flat
            bool fromBehind = Vector3.Angle(bestTransform.forward, toOllie) > m_backstabAngle; // Behind the enemy
            bool alerted = best is IAlertable a && a.IsAlerted; // Has the enemy seen Ollie?
            var movement = owner.GetComponent<PlayerMovement>(); // Crouch state
            bool crouched = !m_requireCrouch || (movement && movement.IsCrouching); // Sneaking
            bool stunnedBoss = best is BossReplacement boss && boss.IsOpen; // Boss blind, dizzy or hypnotized by a memory
            LastWasBackstab = (fromBehind && !alerted && crouched) || stunnedBoss || best is BossCopy; // Stealth takedown, or something that any hit bursts

            if (m_requireStealth && !LastWasBackstab && m_openHitsToErase > 0 && best is EnemyAI guard && !(best is BossReplacement)) // No stealth: last resort, it takes more hits
            {
                if (guard.TakeOpenHit(owner, m_openHitsToErase, m_staggerTime)) // Enough hits
                    best.TakeDamage(new DamageInfo { Type = DamageType.Corrector, Amount = m_damage, InstantKill = true, Silent = true, HitPoint = bestTransform.position, Origin = owner.position, Source = owner.gameObject }); // Erased, silently
                return true; // Swing done
            }

            if (m_requireStealth && !LastWasBackstab) // Rule broken: no damage, tell her why
            {
                MeleeMissReason reason = alerted ? MeleeMissReason.Seen : !fromBehind ? MeleeMissReason.NotFromBehind : MeleeMissReason.NotCrouched; // First rule that failed
                OnMiss?.Invoke(bestTransform, reason); // Feedback / tutorial
                return true; // The swing still happens
            }

            best.TakeDamage(new DamageInfo // Build hit data
            {
                Type = DamageType.Corrector, // Melee hit
                Amount = m_damage, // Boss health points
                InstantKill = true, // A takedown always erases a guard
                Silent = LastWasBackstab, // A stealth hit makes no noise
                HitPoint = bestTransform.position, // Where it landed
                Origin = owner.position, // Ollie's position
                Source = owner.gameObject // Ollie
            });
            OnTakedown?.Invoke(bestTransform, bestTransform.position + Vector3.up); // Feedback
            return true; // Attack done
        }

        /// <summary>True if a swing toward that target would touch it from where Ollie is (hints).</summary>
        public bool Reaches(Transform target)
        {
            Transform owner = Owner; // Ollie
            Vector3 to = target.position - owner.position; // Toward the target
            to.y = 0f; // Flat
            Vector3 center = owner.position + Vector3.up * 0.9f + to.normalized * (m_range * 0.5f); // Same sphere as the attack
            int count = Physics.OverlapSphereNonAlloc(center, m_range, m_hits, m_hitLayers, QueryTriggerInteraction.Ignore); // What it would touch
            for (int i = 0; i < count; i++) if (m_hits[i].transform.IsChildOf(target)) return true; // The target or a part of it
            return false; // Too far
        }

        // Draws the hit area in the Scene view when the player is selected.
        void OnDrawGizmosSelected()
        {
            Transform owner = Owner; // Ollie (not the scene root)
            Gizmos.color = new Color(1f, 1f, 1f, 0.25f); // Soft white
            Gizmos.DrawWireSphere(owner.position + Vector3.up * 0.9f + owner.forward * (m_range * 0.5f), m_range); // Hit sphere
        }
    }
}
