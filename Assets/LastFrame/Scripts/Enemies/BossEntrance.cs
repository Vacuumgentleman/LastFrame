using System.Collections; // Coroutines
using System.Collections.Generic; // Lists
using LastFrame.GameFeel; // CinematicDirector, FeelPopups, GameFeelDirector
using LastFrame.Level; // BossGate
using UnityEngine; // MonoBehaviour

namespace LastFrame.Enemies // Enemy scripts of Last Frame
{
    /// <summary>
    /// 05/12: El Reemplazo is not in the arena until Ollie walks in. When the arena door shuts behind her (BossGate.OnSealed),
    /// the level pauses, a swirl of ink and digital pixels gathers in the middle and the boss materializes with a flash.
    /// Then it talks (AI is the future, Ollie is old-fashioned) and the fight starts. Lives on the boss.
    /// Until then the boss is hidden: renderers and colliders off, AI and moveset paused, boss bar hidden.
    /// </summary>
    [RequireComponent(typeof(BossReplacement))] // Same object as the boss
    public class BossEntrance : MonoBehaviour // Boss appearance cinematic
    {
        [System.Serializable]
        public struct Line // One line of the entrance dialogue
        {
            public bool Ollie; // Who speaks (false = the boss)
            [TextArea] public string Text; // Text Animator tags allowed
            public float Seconds; // Not used since 08/12: each line waits for a key
        }

        [SerializeField] string m_bossName = "El Reemplazo"; // Speaker tag of the boss
        [SerializeField] string m_ollieName = "Ollie"; // Speaker tag of Ollie
        [SerializeField] Color m_bossColor = new Color(0.45f, 0.9f, 1f); // Digital cyan
        [SerializeField] Color m_ollieColor = new Color(1f, 0.72f, 0.38f); // Warm ink orange
        [SerializeField] Line[] m_lines =
        {
            new Line { Text = "Vaya, vaya... la caricatura que se niega a desaparecer.", Seconds = 3.2f },
            new Line { Text = "Mírate: trazos a mano, tinta que se corre, fotogramas que se tuercen. <shake>Eres un borrador del siglo pasado.</shake>", Seconds = 4f },
            new Line { Text = "Yo soy el futuro. Me hicieron con <wave>IA</wave>, copiando el arte de otros. Por eso soy perfecta.", Seconds = 4f },
            new Line { Ollie = true, Text = "Pero tampoco recuerda nada de lo que dibuja.", Seconds = 3f },
            new Line { Text = "El estudio ya decidió. Hoy te reemplazo... <shake>¡para siempre!</shake>", Seconds = 3.2f },
        };

        [Header("Effects")]
        [SerializeField] float m_gatherSeconds = 1.6f; // Swirl before the boss shows
        [SerializeField] float m_growSeconds = 0.55f; // Pop from tiny to full size
        [SerializeField] float m_shotHeight = 3.7f; // Height the camera looks at (08/12: the black bar cut its head)
        [SerializeField] Color m_inkColor = new Color(0.12f, 0.08f, 0.18f); // Ink swirl
        [SerializeField] Color m_pixelColor = new Color(0.45f, 0.95f, 1f); // Digital pixels

        static BossEntrance s_instance; // Scene instance
        /// <summary>False while the boss has not appeared yet (BossMoveset waits). True when there is no entrance in the scene.</summary>
        public static bool Ready => !s_instance || s_instance.m_done;

        BossReplacement m_boss; BossMoveset m_moveset; BossRigAnimator m_rig; // Boss parts
        readonly List<Renderer> m_hiddenRenderers = new List<Renderer>(); // Turned back on when it appears
        readonly List<Collider> m_hiddenColliders = new List<Collider>(); // Same
        readonly List<Behaviour> m_hiddenBehaviours = new List<Behaviour>(); // Vision cone, destination marker
        bool m_done, m_playing; // State
        Vector3 m_scale; // Real size

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_instance = null; }

        void Awake()
        {
            s_instance = this;
            m_boss = GetComponent<BossReplacement>();
            m_moveset = GetComponent<BossMoveset>();
            m_rig = GetComponentInChildren<BossRigAnimator>(true);
            m_scale = transform.localScale;
            if (m_moveset) m_moveset.SkipIntro(); // This cinematic replaces the old name card
        }

        void OnEnable() { BossGate.OnSealed += HandleSealed; }
        void OnDisable() { BossGate.OnSealed -= HandleSealed; }
        void OnDestroy() { if (s_instance == this) s_instance = null; }

        IEnumerator Start()
        {
            for (int i = 0; i < 30 && m_rig && !m_rig.IsFitted; i++) yield return null; // 05/12: the rig fits its feet to the floor on its first frames, measuring visible parts; hiding it before made it sink into the floor
            Hide();
            yield return null; // The boss bar shows itself in its Start: hide it after
            SetBossBar(false);
        }

        // Hides the boss: nothing to see, hit or hear until the entrance.
        void Hide()
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true)) if (r.enabled) { r.enabled = false; m_hiddenRenderers.Add(r); }
            foreach (var c in GetComponentsInChildren<Collider>(true)) if (c.enabled) { c.enabled = false; m_hiddenColliders.Add(c); }
            m_boss.enabled = false; // No senses, no "!" while hidden
            if (m_moveset) m_moveset.enabled = false;
            foreach (var b in GetComponentsInChildren<VisionConeDisplay>(true)) if (b.enabled) { b.enabled = false; m_hiddenBehaviours.Add(b); } // Its cone would give it away
            foreach (var b in GetComponentsInChildren<EnemyDestinationDisplay>(true)) if (b.enabled) { b.enabled = false; m_hiddenBehaviours.Add(b); }
        }

        void Show()
        {
            foreach (var r in m_hiddenRenderers) if (r) r.enabled = true;
            foreach (var c in m_hiddenColliders) if (c) c.enabled = true;
            foreach (var b in m_hiddenBehaviours) if (b) b.enabled = true;
            m_hiddenRenderers.Clear(); m_hiddenColliders.Clear(); m_hiddenBehaviours.Clear();
        }

        void SetBossBar(bool on)
        {
            var hud = FindAnyObjectByType<LastFrame.UI.BossHealthHUD>(FindObjectsInactive.Include);
            if (hud) hud.SetVisible(on);
        }

        void HandleSealed(BossGate gate)
        {
            if (m_done || m_playing) return;
            m_playing = true;
            if (CinematicDirector.Instance) CinematicDirector.Play(Entrance());
            else { Show(); Finish(); }
        }

        void Finish()
        {
            transform.localScale = m_scale;
            m_boss.enabled = true;
            if (m_moveset) m_moveset.enabled = true;
            SetBossBar(true);
            m_done = true; m_playing = false;
            if (m_boss.InkFight) m_boss.InkFight.Begin(); // New fight
            Debug.Log("[BossEntrance] El Reemplazo appeared: the fight starts", this);
        }

        // ---------- The cinematic (the level is paused, everything runs in real time) ----------

        IEnumerator Entrance()
        {
            var director = CinematicDirector.Instance;
            Vector3 center = transform.position;
            var gate = FindAnyObjectByType<BossGate>();
            if (gate) // She sees that she is locked in, at her own pace
            {
                yield return director.ShotOf(gate.transform.position, null, 0.01f, 0.8f, 34f, 2f); // High enough to read the sign
                yield return director.Read("<shake>¡La reja se cerró detrás de ti!</shake>");
            }
            if (m_boss.InkFight) yield return m_boss.InkFight.Theft(); // New fight: it is made of her memories

            // Swirl: ink and pixels pulled to the middle while the lights flicker.
            var fx = BuildSwirl(center);
            var lights = new List<Light>();
            foreach (var l in FindObjectsByType<Light>()) if (l.type != LightType.Directional && (l.transform.position - center).sqrMagnitude < 20f * 20f) lights.Add(l);
            var baseIntensity = new float[lights.Count];
            for (int i = 0; i < lights.Count; i++) baseIntensity[i] = lights[i].intensity;
            yield return director.ShotOf(center, null, 0.01f, 0.92f, -1f, m_shotHeight); // Whole body between the top bar and the caption
            director.ShowCaption(m_boss.InkFight ? "<wave>¡Algo se está dibujando con ellos!</wave>" : "<wave>Algo se está dibujando solo...</wave>");
            for (float t = 0f; t < m_gatherSeconds; t += Time.unscaledDeltaTime)
            {
                float flicker = Mathf.PerlinNoise(Time.unscaledTime * 18f, 0.3f) < 0.45f ? 0.25f : 1f;
                for (int i = 0; i < lights.Count; i++) if (lights[i]) lights[i].intensity = baseIntensity[i] * flicker;
                yield return null;
            }
            for (int i = 0; i < lights.Count; i++) if (lights[i]) lights[i].intensity = baseIntensity[i];
            director.HideCaption();

            // Pop: flash, burst and the boss grows from a dot.
            fx.burst.Play();
            Show();
            if (m_rig) { m_rig.UseUnscaledTime(true); m_rig.Perform(m_rig.CallState, 999f, 1f); }
            if (GameFeelDirector.Instance) GameFeelDirector.Instance.BossImpact(center, true);
            FeelPopups.Show("<shake>¡ZZZT!</shake>", center + Vector3.up * 6.4f, m_pixelColor, 1.5f, 1.4f);
            var flash = BuildFlash(center);
            for (float t = 0f; t < m_growSeconds; t += Time.unscaledDeltaTime)
            {
                float k = t / m_growSeconds;
                float s = k < 0.7f ? Mathf.Lerp(0.05f, 1.15f, k / 0.7f) : Mathf.Lerp(1.15f, 1f, (k - 0.7f) / 0.3f); // Overshoot
                transform.localScale = m_scale * s;
                flash.intensity = Mathf.Lerp(40f, 0f, k);
                yield return null;
            }
            transform.localScale = m_scale;
            Destroy(flash.gameObject);
            fx.swirl.Stop();

            // Dialogue.
            if (m_boss.InkFight) yield return m_boss.InkFight.Dialogue(); // New fight: its own lines
            else foreach (var line in m_lines)
            {
                string who = line.Ollie ? m_ollieName : m_bossName;
                Color c = line.Ollie ? m_ollieColor : m_bossColor;
                yield return director.Read($"<color=#{ColorUtility.ToHtmlStringRGB(c)}><b>{who}:</b></color> {line.Text}"); // Any key
            }
            director.HideCaption();
            if (GameFeelDirector.Instance && !m_boss.InkFight) GameFeelDirector.Instance.BossRoar(center);
            yield return director.Hold(0.6f);
            if (m_rig) { m_rig.StopPerforming(); m_rig.UseUnscaledTime(false); }
            Destroy(fx.root, 3f);
            yield return director.ReturnToPlayer();
            if (m_boss.InkFight) yield return m_boss.InkFight.FirstTip(); // New fight: what to do
            Finish();
        }

        struct Swirl { public GameObject root; public ParticleSystem swirl, burst; }

        // Two particle systems in real time: a swirl that gathers and a burst when the boss appears.
        Swirl BuildSwirl(Vector3 center)
        {
            var root = new GameObject("FX · Entrada del jefe");
            root.transform.position = center + Vector3.up * 2.8f; // Middle of its body (it is drawn leaning back, like the camera)
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0); mat.renderQueue = 3000;

            var swirl = NewSystem(root.transform, "Remolino", mat);
            var main = swirl.main; main.startLifetime = 1.1f; main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.32f); main.maxParticles = 400;
            main.startColor = new ParticleSystem.MinMaxGradient(m_inkColor, m_pixelColor);
            var em = swirl.emission; em.rateOverTime = 220f;
            var sh = swirl.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 3.2f; sh.rotation = new Vector3(90f, 0f, 0f);
            var vel = swirl.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
            vel.orbitalY = new ParticleSystem.MinMaxCurve(5f); vel.radial = new ParticleSystem.MinMaxCurve(-2.6f);
            vel.x = vel.z = new ParticleSystem.MinMaxCurve(0f, 0f); vel.y = new ParticleSystem.MinMaxCurve(0.4f, 1.4f); // Same mode on the three axes (08/12: hundreds of errors in the console)
            var col = swirl.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) }); col.color = g;
            swirl.Play();

            var burst = NewSystem(root.transform, "Estallido", mat);
            var bm = burst.main; bm.loop = false; bm.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f); bm.startSpeed = new ParticleSystem.MinMaxCurve(5f, 11f); bm.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.45f); bm.maxParticles = 300; bm.gravityModifier = 0.6f;
            bm.startColor = new ParticleSystem.MinMaxGradient(m_inkColor, m_pixelColor);
            var be = burst.emission; be.rateOverTime = 0f; be.SetBursts(new[] { new ParticleSystem.Burst(0f, 160) });
            var bs = burst.shape; bs.shapeType = ParticleSystemShapeType.Sphere; bs.radius = 0.6f;
            var bc = burst.colorOverLifetime; bc.enabled = true; bc.color = g;
            return new Swirl { root = root, swirl = swirl, burst = burst };
        }

        static ParticleSystem NewSystem(Transform parent, string name, Material mat)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.useUnscaledTime = true; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.material = mat; r.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        Light BuildFlash(Vector3 center)
        {
            var go = new GameObject("Destello (entrada)"); go.transform.position = center + Vector3.up * 2f;
            var l = go.AddComponent<Light>(); l.type = LightType.Point; l.range = 14f; l.color = Color.Lerp(m_pixelColor, Color.white, 0.5f); l.intensity = 40f;
            return l;
        }
    }
}
