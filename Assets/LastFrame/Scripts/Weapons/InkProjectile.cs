using LastFrame.Core; // IDamageable, DamageInfo
using UnityEngine; // Collider, Vector3

namespace LastFrame.Weapons // Weapon scripts of Last Frame
{
    /// <summary>
    /// Ink drop fired by the pen. Kills the enemy it hits in one shot (team decision 26/11) and makes noise at the impact.
    /// The shot itself is silent; only the impact makes noise, and enemies go to the impact point (distraction).
    /// </summary>
    public class InkProjectile : Projectile // Ink drop (OOP: inherits Projectile)
    {
        [Tooltip("Team decision 26/11: one ink hit dissolves the enemy. Untick to go back to damage points.")]
        [SerializeField] bool m_oneHitKill = true; // True = enemy dissolves on the first hit
        [SerializeField] int m_damage = 1; // Damage points used only when one-hit kill is off
        [Tooltip("How far enemies hear the impact, in meters (GDD: 5 m).")]
        [SerializeField] float m_impactNoiseRadius = 5f; // Impact noise range

        // Applies ink damage and releases the impact noise, then removes the drop.
        [Header("Aim assist (05/12: far shots missed too often)")]
        [Tooltip("Enemies closer than this to the drop count as hit (meters), even if the small collider misses.")]
        [SerializeField] float m_assistRadius = 0.85f; // Generous hitbox
        [Tooltip("Max angle (degrees) between the flight and an enemy for the drop to curve toward it.")]
        [SerializeField] float m_homingAngle = 16f; // Gentle magnetism
        [SerializeField] float m_homingRange = 16f; // Meters
        [SerializeField] float m_homingTurn = 140f; // Degrees per second of curve

        readonly Collider[] m_near = new Collider[12]; // Reused buffer
        Transform m_homingTarget; // Enemy it curves toward
        Vector3 m_lastVelocity; // Flight direction before the impact (10/12: splash and stain)

        // Generous hitbox and a gentle curve toward the enemy she aimed at.
        void FixedUpdate()
        {
            if (!Owner) return; // Not launched yet
            int n = Physics.OverlapSphereNonAlloc(transform.position, m_assistRadius, m_near, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = m_near[i];
                if (!c || c.transform.IsChildOf(Owner.transform)) continue; // Not Ollie
                if (c.GetComponentInParent<LastFrame.Enemies.EnemyAI>() == null && c.GetComponentInParent<IDamageable>() == null) continue; // Only targets
                if (c.GetComponentInParent<LastFrame.Enemies.EnemyAI>() is LastFrame.Enemies.EnemyAI ai && ai.State == LastFrame.Enemies.EnemyState.Dead) continue; // Already erased
                HitOnce(c, c.bounds.ClosestPoint(transform.position)); // Close enough
                return;
            }
            Vector3 v = Body.linearVelocity; if (v.sqrMagnitude < 0.01f) return;
            m_lastVelocity = v; // Remember the flight
            if (!m_homingTarget) m_homingTarget = FindHomingTarget(v);
            if (!m_homingTarget) return;
            Vector3 to = m_homingTarget.position + Vector3.up * 0.9f - transform.position; // Chest
            Body.linearVelocity = Vector3.RotateTowards(v, to.normalized * v.magnitude, m_homingTurn * Mathf.Deg2Rad * Time.fixedDeltaTime, 0f); // Curve a little
        }

        Transform FindHomingTarget(Vector3 velocity)
        {
            Transform best = null; float bestAngle = m_homingAngle;
            foreach (var e in FindObjectsByType<LastFrame.Enemies.EnemyAI>())
            {
                if (e.State == LastFrame.Enemies.EnemyState.Dead) continue;
                if (e is LastFrame.Enemies.BossReplacement boss && boss.InkFight && boss.InkFight.IsAmongCopies) continue; // The curve would give the real one away
                Vector3 to = e.transform.position + Vector3.up * 0.9f - transform.position;
                if (to.magnitude > m_homingRange) continue;
                float a = Vector3.Angle(velocity, to);
                if (a < bestAngle) { bestAngle = a; best = e.transform; }
            }
            return best;
        }

        protected override void OnHit(Collider other, Vector3 point)
        {
            var target = other.GetComponentInParent<IDamageable>(); // Enemy, camera or dummy
            if (target != null) // Hit something that takes damage
            {
                target.TakeDamage(new DamageInfo // Build hit data
                {
                    Type = DamageType.Ink, // Pen hit
                    Amount = m_damage, // 1 point
                    InstantKill = m_oneHitKill, // One shot dissolves the enemy
                    Silent = false, // Ink makes noise
                    HitPoint = point, // Impact point
                    Origin = Owner ? Owner.transform.position : point, // Where it was fired from
                    Source = Owner // Ollie
                });
            }

            foreach (var own in GetComponentsInChildren<Collider>()) own.enabled = false; // The rays below must not hit the drop itself
            Vector3 flight = m_lastVelocity.sqrMagnitude > 0.01f ? m_lastVelocity.normalized : transform.forward; // Where it was going
            if (target != null) LastFrame.GameFeel.InkSplashFx.Hit(point, flight); // 10/12: splash and a puddle under the target
            else LastFrame.GameFeel.InkSplashFx.Miss(point, SurfaceNormal(point, flight)); // 10/12: splash and a stain where it landed

            NoiseEvents.Emit(point, m_impactNoiseRadius, NoiseSource.InkImpact); // Enemies near the impact go to this exact point
            NoiseRingFlash.Spawn(point, m_impactNoiseRadius); // Debug ring on the floor (if enabled)

            Destroy(gameObject); // The drop is used up
        }

        // Normal of the surface it hit: a short ray along the flight, else floor or the way back.
        static Vector3 SurfaceNormal(Vector3 point, Vector3 flight)
        {
            if (Physics.Raycast(point - flight * 0.4f, flight, out RaycastHit hit, 0.8f, ~0, QueryTriggerInteraction.Ignore)) return hit.normal; // The real surface
            if (point.y < 0.2f) return Vector3.up; // Floor
            Vector3 back = -flight; back.y = 0f; return back.sqrMagnitude > 0.001f ? back.normalized : Vector3.up; // A wall
        }
    }
}
