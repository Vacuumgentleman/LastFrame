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

        [Header("Look (10/12: a drop of ink, not a ball)")]
        [SerializeField] Color m_inkColor = new Color(0.36f, 0.1f, 0.58f); // Same purple as the ink pots and the stains
        [SerializeField] Vector3 m_dropShape = new Vector3(0.8f, 0.8f, 1.7f); // Stretched along the flight
        [SerializeField] float m_trailTime = 0.16f; // Seconds of tail
        Transform m_head; TrailRenderer m_trail; // Drawn drop and its tail
        static Material s_headMaterial; // Purple copy of MAT_InkDrop

        // Forgets the copy (domain reload off).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_headMaterial = null; }

        // Builds the drop look: the ball is hidden, a stretched copy points where it flies and leaves a tapering tail.
        protected override void Awake()
        {
            base.Awake(); // Rigidbody
            var ball = GetComponent<MeshRenderer>(); var mesh = GetComponent<MeshFilter>(); // Old look
            if (!ball || !mesh) return; // Nothing to reshape
            m_head = new GameObject("Gota").transform; m_head.SetParent(transform, false); m_head.localScale = m_dropShape; // Teardrop-ish
            var headRenderer = m_head.gameObject.AddComponent<MeshRenderer>(); m_head.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh; // Same sphere
            if (!s_headMaterial) { s_headMaterial = new Material(ball.sharedMaterial) { name = "InkDrop purple (auto)" }; s_headMaterial.SetColor("_BaseColor", m_inkColor); } // One shared copy in purple
            headRenderer.sharedMaterial = s_headMaterial; headRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // Look
            ball.enabled = false; // The collider stays round
            var tail = new GameObject("Estela").transform; tail.SetParent(transform, false); // Own object: it stays a moment after the hit
            m_trail = tail.gameObject.AddComponent<TrailRenderer>(); // Tail (width is in world units)
            m_trail.time = m_trailTime; m_trail.minVertexDistance = 0.04f; m_trail.numCapVertices = 2; // Smooth
            m_trail.widthCurve = new AnimationCurve(new Keyframe(0f, transform.localScale.x * 0.8f), new Keyframe(1f, 0f)); // Thin out
            var shader = Shader.Find("Sprites/Default"); if (shader) m_trail.sharedMaterial = new Material(shader) { name = "InkTrail (auto)" }; // Plain colour
            var fade = new Gradient(); fade.SetKeys(new[] { new GradientColorKey(m_inkColor, 0f), new GradientColorKey(m_inkColor * 1.4f, 1f) }, new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0f, 1f) }); // Fades
            m_trail.colorGradient = fade; m_trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // Look
        }

        // The drop points where it flies.
        void LateUpdate()
        {
            if (!m_head || !Body) return; // No look
            Vector3 v = Body.linearVelocity; if (v.sqrMagnitude > 0.01f) m_head.rotation = Quaternion.LookRotation(v); // Along the flight
        }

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

            if (m_trail) { m_trail.transform.SetParent(null, true); m_trail.emitting = false; m_trail.autodestruct = true; } // The tail fades by itself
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
