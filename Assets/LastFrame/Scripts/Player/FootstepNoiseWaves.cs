using LastFrame.Core; // DebugRanges (shared line setup)
using LastFrame.Enemies; // EnemyAI (hearing threshold, who heard the step)
using Senses2026; // Noise (Ollie's real footsteps)
using UnityEngine; // MonoBehaviour, LineRenderer, Color
using UnityEngine.AI; // NavMesh (walls stop the wave, sound goes around)

namespace LastFrame.Player // Player scripts of Last Frame
{
    /// <summary>
    /// Player feedback: every real footstep sends a wave out from Ollie's feet, as big as the distance at which
    /// that step can be heard. It uses the dB Senses really releases (running, walking, crouching, wood louder,
    /// carpet quieter), so the player sees how much noise she makes without one circle per enemy.
    /// The wave stops at walls (behind them the sound has to go around through the doors, so it is heard much less),
    /// and every enemy that really hears the step gets a small flash at its feet, with the same rule Senses uses.
    /// Steps nobody can hear (walking, crouching on a plain floor) make no wave.
    /// </summary>
    [RequireComponent(typeof(Noise))] // Source of the footsteps
    public class FootstepNoiseWaves : MonoBehaviour // Ollie's noise feedback
    {
        [Tooltip("Received dB an enemy needs to hear a step. Replaced by the enemies' own threshold when there are enemies.")]
        [SerializeField] float m_hearThresholdDb = 41f; // Same as EnemyAI m_hearAwareness
        [Tooltip("Steps heard closer than this (meters) make no wave.")]
        [SerializeField] float m_minRadius = 0.6f; // Practically silent
        [SerializeField] float m_growTime = 0.35f; // Seconds to reach full size
        [SerializeField] float m_fadeTime = 0.45f; // Seconds fading at full size
        [SerializeField] float m_lineWidth = 0.08f; // Wave thickness
        [Tooltip("Color by how far the step is heard: quiet, medium (~9 m, running) and loud (14 m+, running on wood).")]
        [SerializeField] Color m_quietColor = new Color(1f, 1f, 1f, 0.7f); // Soft white
        [SerializeField] Color m_mediumColor = new Color(1f, 0.6f, 0.15f, 0.9f); // Orange
        [SerializeField] Color m_loudColor = new Color(1f, 0.25f, 0.2f, 1f); // Red
        [SerializeField] float m_mediumRadius = 8f; // Meters for full orange
        [SerializeField] float m_loudRadius = 13f; // Meters for full red
        [Tooltip("Stop the wave at tall walls instead of drawing a full circle through them.")]
        [SerializeField] bool m_clipAtWalls = true; // Wave follows the room
        [Tooltip("Height of the wall check (meters). Anything lower (furniture, counters) lets the wave through.")]
        [SerializeField] float m_wallCheckHeight = 2.1f; // Above the furniture, below the walls
        [Tooltip("Flash a small ring at the feet of every enemy that really hears the step.")]
        [SerializeField] bool m_markListeners = true; // "This one heard you"
        [Tooltip("Show the waves only while the F3 debug view is on.")]
        [SerializeField] bool m_onlyWithDebugView = false; // Player feedback by default

        const int k_pool = 10; // Waves alive at once (2 steps per second x ~0.8 s, plus thrown and pushed props)
        const int k_marks = 8; // Listener flashes alive at once
        const int k_segments = 72; // Points per wave
        const int k_arcs = 8; // Pieces a wave can break into against walls
        const float k_markTime = 0.6f; // Seconds a listener flash lasts

        Noise m_noise; // Ollie's Senses noise
        Transform m_holder; // Parent of the runtime lines (not under Ollie: waves stay where the step was)
        LineRenderer[][] m_arcs; // Pooled wave lines: per wave, one line per arc between walls
        float[] m_age; // Seconds since each wave started (-1 = free)
        float[] m_radius; // Full radius of each wave
        float[][] m_reach; // Per wave and direction: distance to the first wall
        Vector3[] m_center; // Where each step was
        Color[] m_color; // Color of each wave
        int m_next; // Next wave slot

        LineRenderer[] m_markLines; // Pooled listener flashes
        float[] m_markAge; // Seconds since each flash started (-1 = free)
        Transform[] m_markTarget; // Enemy each flash follows
        Color[] m_markColor; // Color of each flash
        int m_nextMark; // Next flash slot

        EnemyAI[] m_enemies; // Cached enemies (refreshed now and then)
        float m_nextEnemyRefresh; // When to look for enemies again
        NavMeshPath m_path; // Reused path for the listener check

        // Creates the pooled lines.
        void Awake()
        {
            m_noise = GetComponent<Noise>(); // Required component
            m_holder = new GameObject("Ondas de ruido").transform; // Runtime only
            m_holder.gameObject.hideFlags = HideFlags.DontSave; // Never saved in the scene
            m_arcs = new LineRenderer[k_pool][]; m_age = new float[k_pool]; m_radius = new float[k_pool]; m_reach = new float[k_pool][]; m_center = new Vector3[k_pool]; m_color = new Color[k_pool];
            for (int i = 0; i < k_pool; i++) { m_arcs[i] = new LineRenderer[k_arcs]; for (int a = 0; a < k_arcs; a++) { m_arcs[i][a] = DebugRanges.CreateLine(m_holder, "Onda", m_lineWidth); m_arcs[i][a].enabled = false; } m_age[i] = -1f; m_reach[i] = new float[k_segments]; }
            m_markLines = new LineRenderer[k_marks]; m_markAge = new float[k_marks]; m_markTarget = new Transform[k_marks]; m_markColor = new Color[k_marks];
            for (int i = 0; i < k_marks; i++) { m_markLines[i] = DebugRanges.CreateLine(m_holder, "Te ha oído", m_lineWidth * 1.4f); m_markLines[i].loop = true; m_markLines[i].enabled = false; m_markAge[i] = -1f; }
            m_path = new NavMeshPath(); // Reused
        }

        // Uses the enemies' real threshold when there are enemies.
        void Start()
        {
            var enemy = FindAnyObjectByType<EnemyAI>(); // All enemies share it for now
            if (enemy) m_hearThresholdDb = enemy.HearThreshold; // Same rule the AI uses
        }

        public static FootstepNoiseWaves Instance { get; private set; } // Ollie's wave drawer: props that make noise use it too

        void OnEnable() { GetComponent<Noise>().OnAnyNoiseReleased += ShowNoise; Instance = this; } // Listen to the real footsteps
        void OnDisable() { if (m_noise) m_noise.OnAnyNoiseReleased -= ShowNoise; if (Instance == this) Instance = null; } // Stop listening

        // A noise (footstep, or a prop that falls or hits something): a wave as big as its hearing distance, and a flash on every enemy that hears it.
        public void ShowNoise(float db, Vector3 position)
        {
            float radius = Mathf.Pow(10f, (db - m_hearThresholdDb) / 20f); // dB - 20 log10(d) = threshold
            if (radius < m_minRadius) return; // Nobody can hear it
            Color color = radius <= m_mediumRadius ? Color.Lerp(m_quietColor, m_mediumColor, Mathf.InverseLerp(m_minRadius, m_mediumRadius, radius)) : Color.Lerp(m_mediumColor, m_loudColor, Mathf.InverseLerp(m_mediumRadius, m_loudRadius, radius)); // Louder = redder

            int i = m_next; m_next = (m_next + 1) % k_pool; // Wave slot
            m_age[i] = 0f; m_radius[i] = radius; m_color[i] = color; // Start
            m_center[i] = new Vector3(position.x, position.y + 0.04f, position.z); // Slightly above the floor
            ComputeReach(position, radius, m_reach[i]); // Where the walls are

            if (m_markListeners) MarkListeners(db, position, color); // Who heard it
        }

        // For each direction, how far the wave travels before a wall. Only tall things stop it (a ray at m_wallCheckHeight):
        // sound goes around furniture easily, but behind a room wall it has to find a door, so the wave ends there.
        void ComputeReach(Vector3 position, float radius, float[] reach)
        {
            Vector3 origin = new Vector3(position.x, position.y + m_wallCheckHeight, position.z); // Above the furniture
            for (int k = 0; k < k_segments; k++) // Every direction
            {
                reach[k] = radius; // Default: open space
                if (!m_clipAtWalls) continue; // Full circle
                float a = k * Mathf.PI * 2f / k_segments; // Angle
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); // Direction
                foreach (var hit in Physics.RaycastAll(origin, dir, radius, ~0, QueryTriggerInteraction.Ignore)) // Everything on the way
                {
                    if (hit.collider is CharacterController || hit.collider.GetComponentInParent<EnemyAI>()) continue; // People do not stop sound
                    if (hit.distance < reach[k]) reach[k] = Mathf.Max(0.05f, hit.distance); // Closest wall
                }
            }
        }

        // Same rule as the Senses noise (with the LastFrame NavMesh patch): enemies that receive at least the threshold get a flash.
        void MarkListeners(float db, Vector3 position, Color color)
        {
            if (Time.time >= m_nextEnemyRefresh || m_enemies == null) { m_enemies = FindObjectsByType<EnemyAI>(FindObjectsSortMode.None); m_nextEnemyRefresh = Time.time + 2f; } // Enemies appear and get erased
            foreach (var enemy in m_enemies)
            {
                if (!enemy || enemy.State == EnemyState.Dead) continue; // Erased
                float straight = Vector3.Distance(position, enemy.transform.position); // Open-space distance
                if (db - 20f * Mathf.Log10(Mathf.Max(straight, 0.1f)) < m_hearThresholdDb) continue; // Too far even without walls
                float distance = straight * 4f; // No path = closed wall (same as NoiseRecivers)
                if (NavMesh.SamplePosition(position, out NavMeshHit from, 2f, NavMesh.AllAreas) && NavMesh.SamplePosition(enemy.transform.position, out NavMeshHit to, 2f, NavMesh.AllAreas) &&
                    NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, m_path) && m_path.status == NavMeshPathStatus.PathComplete)
                {
                    float length = 0f; var corners = m_path.corners; // Path around the walls
                    for (int c = 1; c < corners.Length; c++) length += Vector3.Distance(corners[c - 1], corners[c]);
                    distance = Mathf.Max(length, straight); // Never shorter than the straight line
                }
                if (db - 20f * Mathf.Log10(Mathf.Max(distance, 0.1f)) < m_hearThresholdDb) continue; // The walls muffled it
                int i = m_nextMark; m_nextMark = (m_nextMark + 1) % k_marks; // Flash slot
                m_markAge[i] = 0f; m_markTarget[i] = enemy.transform; m_markColor[i] = color; // Start
            }
        }

        // Grows each wave to its radius (stopped by walls), then fades it out; animates the listener flashes.
        void LateUpdate()
        {
            bool visible = !m_onlyWithDebugView || DebugRanges.Visible; // Player feedback or debug only
            float total = m_growTime + m_fadeTime; // Wave life
            for (int i = 0; i < k_pool; i++)
            {
                if (m_age[i] < 0f) continue; // Free slot
                m_age[i] += Time.deltaTime; // Advance
                if (m_age[i] >= total || !visible) { if (m_age[i] >= total) m_age[i] = -1f; HideArcs(i, 0); continue; } // Done or hidden
                float grow = Mathf.Clamp01(m_age[i] / m_growTime); // 0..1 size
                float ease = 1f - (1f - grow) * (1f - grow); // Fast start, soft stop
                float alpha = m_age[i] <= m_growTime ? 1f : 1f - (m_age[i] - m_growTime) / m_fadeTime; // Fade at the end
                Color c = m_color[i]; c.a *= alpha; // Fading color
                float r = Mathf.Max(0.05f, m_radius[i] * ease); // Current size
                DrawWave(i, r, c); // Wavefront, broken where it already reached a wall
            }

            for (int i = 0; i < k_marks; i++)
            {
                if (m_markAge[i] < 0f) continue; // Free slot
                m_markAge[i] += Time.deltaTime; // Advance
                if (m_markAge[i] >= k_markTime || !m_markTarget[i]) { m_markAge[i] = -1f; m_markLines[i].enabled = false; continue; } // Done or erased
                m_markLines[i].enabled = visible; // Hidden with the debug view when asked
                if (!visible) continue;
                float t = m_markAge[i] / k_markTime; // 0..1
                Color c = m_markColor[i]; c.a = 1f - t; // Fade out
                m_markLines[i].startColor = m_markLines[i].endColor = c; // Apply
                Vector3 center = m_markTarget[i].position + Vector3.up * 0.05f; // Follows the enemy
                float r = Mathf.Lerp(0.3f, 1.1f, t); // Grows around its feet
                m_markLines[i].positionCount = 32; // Small ring
                for (int k = 0; k < 32; k++) { float a = k * Mathf.PI * 2f / 32; m_markLines[i].SetPosition(k, center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r); }
            }
        }

        // Draws the wavefront of wave i at radius r: the directions that already reached a wall stop drawing,
        // so the circle breaks into arcs that keep travelling through the open parts of the room.
        void DrawWave(int i, float r, Color c)
        {
            float[] reach = m_reach[i]; // Wall distance per direction
            int firstHidden = -1; // A direction where the wave already hit a wall (start of the scan)
            for (int k = 0; k < k_segments; k++) if (r >= reach[k]) { firstHidden = k; break; }
            if (firstHidden < 0) { SetArc(i, 0, 0, k_segments, r, c, true); HideArcs(i, 1); return; } // Whole circle free
            int arc = 0; int k0 = -1; // Arc being collected
            for (int step = 1; step <= k_segments; step++) // Walk once around, starting after a hidden direction
            {
                int k = (firstHidden + step) % k_segments; // Direction index
                bool free = r < reach[k]; // Wave still travelling here
                if (free && k0 < 0) k0 = step; // Arc starts
                bool arcEnds = k0 >= 0 && (!free || step == k_segments); // Arc ends here
                if (!arcEnds) continue;
                int count = (free ? step + 1 : step) - k0; // Points in the arc
                if (count >= 2 && arc < k_arcs) SetArc(i, arc++, (firstHidden + k0) % k_segments, count, r, c, false); // One line per arc
                k0 = -1; // Ready for the next arc
            }
            HideArcs(i, arc); // Unused lines off
        }

        // Fills one arc line of wave i: count directions from start, at radius r.
        void SetArc(int i, int arc, int start, int count, float r, Color c, bool loop)
        {
            var line = m_arcs[i][arc]; // Pooled line
            line.enabled = true; line.loop = loop; // Closed only for the full circle
            line.startColor = line.endColor = c; // Wave color
            line.positionCount = count; // Points of this arc
            for (int p = 0; p < count; p++) { float a = ((start + p) % k_segments) * Mathf.PI * 2f / k_segments; line.SetPosition(p, m_center[i] + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r); } // On the circle
        }

        // Turns off the arc lines of wave i from index 'from'.
        void HideArcs(int i, int from)
        {
            for (int a = from; a < k_arcs; a++) m_arcs[i][a].enabled = false; // Off
        }

        // Removes the runtime lines with Ollie.
        void OnDestroy()
        {
            if (m_holder) Destroy(m_holder.gameObject); // Waves and flashes
        }
    }
}
