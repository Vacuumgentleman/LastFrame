using System.Collections; // Coroutines
using LastFrame.Enemies; // BossReplacement
using LastFrame.GameFeel; // CinematicDirector, FeelPopups, GameFeelDirector
using UnityEngine; // MonoBehaviour

namespace LastFrame.Level // Level pieces of Last Frame
{
    /// <summary>
    /// 05/12: the round vault door at the back of the boss arena (set 5). It stays shut during the fight. When El Reemplazo
    /// is beaten, a paused cinematic shows the wheel spinning, the bolts sliding back with steam and the heavy door swinging
    /// slowly outward, with light spilling from the little cinema behind it (CinemaProjector).
    /// The pieces are children built in the scene; this script only animates them.
    /// </summary>
    public class VaultDoor : MonoBehaviour // Final vault door
    {
        [SerializeField] Transform m_hinge; // Pivot on the left edge (door leaf is its child)
        [SerializeField] Transform m_leaf; // The round door (pulled out a bit before it swings)
        [SerializeField] Transform m_wheel; // Handle wheel (spins)
        [SerializeField] Transform[] m_bolts; // Locking bolts around the rim (slide toward the center)
        [SerializeField] Collider m_blocker; // Closes the doorway while shut
        [SerializeField] Light m_insideLight; // Warm light of the room behind
        [SerializeField] Renderer[] m_lamps; // Red while locked, green when it opens

        [Header("Timing")]
        [SerializeField] float m_delayAfterDefeat = 3.2f; // Lets the boss dissolve and drop the tape
        [SerializeField] float m_wheelSeconds = 1.6f; // Wheel turns
        [SerializeField] float m_wheelTurns = 2f; // Full turns
        [SerializeField] float m_pullOut = 0.3f; // Meters the door comes out before swinging
        [SerializeField] float m_swingSeconds = 3.4f; // Slow and heavy
        [SerializeField] float m_swingAngle = 105f; // Outward, toward the arena
        [SerializeField] Color m_lockedColor = new Color(1f, 0.2f, 0.15f); // Lamps while shut
        [SerializeField] Color m_openColor = new Color(0.3f, 1f, 0.45f); // Lamps once open
        [SerializeField, TextArea] string m_caption = "<wave>La bóveda se abre...</wave>";
        [SerializeField, TextArea] string m_afterCaption = "Una salita de cine... <bounce>¡el lugar perfecto para tus cintas!</bounce>";

        /// <summary>True once the vault is open.</summary>
        public bool IsOpen { get; private set; }

        BossReplacement m_boss; float m_insideIntensity; bool m_started;

        void Awake()
        {
            if (m_insideLight) { m_insideIntensity = m_insideLight.intensity; m_insideLight.intensity = 0f; }
            SetLamps(m_lockedColor);
        }

        void Start()
        {
            m_boss = FindAnyObjectByType<BossReplacement>(FindObjectsInactive.Include);
            if (m_boss) m_boss.OnDefeated += HandleDefeated;
        }

        void OnDestroy() { if (m_boss) m_boss.OnDefeated -= HandleDefeated; }

        void HandleDefeated() { if (!m_started) StartCoroutine(OpenLater()); }

        IEnumerator OpenLater()
        {
            m_started = true;
            yield return new WaitForSeconds(m_delayAfterDefeat);
            if (CinematicDirector.Instance) CinematicDirector.Play(Open(true));
            else StartCoroutine(Open(false));
        }

        /// <summary>Opens at once without the camera shot (tests).</summary>
        public void OpenNow() { if (!IsOpen) { m_started = true; StartCoroutine(Open(false)); } }

        IEnumerator Open(bool cinematic)
        {
            var director = cinematic ? CinematicDirector.Instance : null;
            Vector3 front = transform.position - transform.forward * 0.4f + Vector3.up * 1.6f; // Arena side
            if (director) { yield return director.ShotOf(transform.position, null, 0.01f, 0.95f, 30f, 1.5f); director.ShowCaption(m_caption); }

            // Wheel spins, bolts slide back one by one.
            var steam = BuildSteam(front);
            Quaternion wheelStart = m_wheel ? m_wheel.localRotation : Quaternion.identity;
            Vector3[] boltStart = new Vector3[m_bolts != null ? m_bolts.Length : 0];
            for (int i = 0; i < boltStart.Length; i++) if (m_bolts[i]) boltStart[i] = m_bolts[i].localPosition;
            int clicks = 0;
            for (float t = 0f; t < m_wheelSeconds; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / m_wheelSeconds);
                if (m_wheel) m_wheel.localRotation = wheelStart * Quaternion.Euler(0f, 0f, -360f * m_wheelTurns * k);
                for (int i = 0; i < boltStart.Length; i++) if (m_bolts[i]) m_bolts[i].localPosition = Vector3.Lerp(boltStart[i], boltStart[i] * 0.72f, k);
                int c = Mathf.FloorToInt(k * 3.999f);
                if (c > clicks) { clicks = c; FeelPopups.Show("<shake>¡CLAC!</shake>", front + PopupOffset(c - 2), new Color(1f, 0.85f, 0.5f), 1f, 0.9f); Play(LastFrame.Audio.SoundIds.DoorUnlock, 0.7f + 0.15f * c); }
                yield return null;
            }
            SetLamps(m_openColor);
            steam.Play();

            // Pulls out, then swings slowly outward while the light spills out.
            Vector3 leafStart = m_leaf ? m_leaf.localPosition : Vector3.zero;
            for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime)
            {
                if (m_leaf) m_leaf.localPosition = leafStart + Vector3.back * m_pullOut * Mathf.SmoothStep(0f, 1f, t / 0.5f);
                yield return null;
            }
            if (m_blocker) m_blocker.enabled = false;
            if (GameFeelDirector.Instance) GameFeelDirector.Instance.BossImpact(front, false);
            Play(LastFrame.Audio.SoundIds.DoorExit, 0.6f);
            Quaternion hingeStart = m_hinge ? m_hinge.localRotation : Quaternion.identity;
            for (float t = 0f; t < m_swingSeconds; t += Time.unscaledDeltaTime)
            {
                float k = t / m_swingSeconds;
                float eased = 1f - Mathf.Pow(1f - k, 3f); // Heavy start, soft stop
                if (m_hinge) m_hinge.localRotation = hingeStart * Quaternion.Euler(0f, m_swingAngle * eased, 0f);
                if (m_insideLight) m_insideLight.intensity = m_insideIntensity * Mathf.SmoothStep(0f, 1f, k);
                yield return null;
            }
            if (m_hinge) m_hinge.localRotation = hingeStart * Quaternion.Euler(0f, m_swingAngle, 0f);
            if (GameFeelDirector.Instance) GameFeelDirector.Instance.BossImpact(transform.position, true);
            FeelPopups.Show("<bounce>¡ABIERTA!</bounce>", front + PopupOffset(0), m_openColor, 1.4f, 1.8f);
            IsOpen = true;
            if (director)
            {
                director.ShowCaption(m_afterCaption);
                yield return director.Hold(2.6f);
                director.HideCaption();
                yield return director.ReturnToPlayer();
            }
            Destroy(steam.gameObject, 4f);
            Debug.Log("[VaultDoor] the vault is open", this);
        }

        // Where a floating word starts: left (-1), middle (0) or right (1) of the door, in front of it and under the CINE sign (08/12: they piled up behind it).
        Vector3 PopupOffset(int side) => transform.right * (side * 2.1f) - transform.forward * 0.9f + Vector3.down * 0.3f; // Arena side

        void SetLamps(Color c)
        {
            if (m_lamps == null) return;
            foreach (var r in m_lamps)
            {
                if (!r) continue;
                var m = r.material;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 2.2f); }
            }
        }

        void Play(string id, float pitch)
        {
            if (LastFrame.Audio.GameAudio.Instance) LastFrame.Audio.GameAudio.Instance.Play(id, transform.position, 1f, pitch);
        }

        static Texture2D s_dot; // Soft round drawing made by code

        // Round puff that fades toward its edge (made once).
        static Texture2D SoftDot()
        {
            if (s_dot) return s_dot; // Already made
            const int n = 64; // Pixels
            s_dot = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave }; // Never saved
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude / (n / 2f); // 0 center, 1 edge
                s_dot.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.2f, 1f, d)))); // Fades out
            }
            s_dot.Apply(); // Ready
            return s_dot;
        }

        // Steam puffs around the rim when the bolts let go (real time, the level is paused).
        ParticleSystem BuildSteam(Vector3 at)
        {
            var go = new GameObject("FX · Vapor de la bóveda"); go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.useUnscaledTime = true; main.playOnAwake = false; main.duration = 1.2f; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f); main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.4f, 1f); main.startColor = new Color(0.95f, 0.93f, 0.88f, 0.55f); main.gravityModifier = -0.15f;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 40), new ParticleSystem.Burst(0.4f, 25) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 1.6f; sh.radiusThickness = 0f; sh.rotation = new Vector3(0f, 0f, 0f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0.6f, 0f), new GradientAlphaKey(0f, 1f) }); col.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            mat.SetFloat("_Surface", 1f); mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); mat.SetInt("_ZWrite", 0); mat.renderQueue = 3000;
            mat.SetTexture("_BaseMap", SoftDot()); // Round puffs (08/12: they were squares)
            r.material = mat;
            return ps;
        }
    }
}
