using System.Collections.Generic; // HashSet
using LastFrame.Collectibles; // Collectible, InkPickup, HeartPickup
using LastFrame.Core; // DamageInfo
using LastFrame.Enemies; // EnemyAI, EnemyState, BossReplacement
using LastFrame.Player; // PlayerHealth, PlayerMovement
using LastFrame.Weapons; // Weapon, InkPen, CorrectorMelee, WeaponSwitcher
using MoreMountains.Feedbacks; // MMF_Player and core feedbacks
using MoreMountains.FeedbacksForThirdParty; // URP volume feedbacks
using MoreMountains.Tools; // Feel tools
using UnityEngine; // MonoBehaviour

namespace LastFrame.GameFeel // Game feel (Feel) of Last Frame
{
    /// <summary>
    /// The game feel of Last Frame, built with Feel (More Mountains). One per set (inside PF_GameFeel).
    /// It listens to the gameplay events that already exist (hits, takedowns, pickups, detection, crouch...) and plays
    /// MMF Players built here in code, so every set gets the same juice without wiring each scene by hand.
    /// Receivers live in the scene (set up by Tools > Last Frame > Game Feel): MMCinemachineCameraShaker and MMCinemachineZoom
    /// on the gameplay Cinemachine camera, vignette / chromatic aberration / lens distortion shakers on the feel volume,
    /// and MMTimeManager for hit-stop and slow motion. All the numbers are on this component to tune them live.
    /// </summary>
    [DefaultExecutionOrder(-50)] // Ready before the gameplay scripts raise events
    public class GameFeelDirector : MonoBehaviour // Game feel hub
    {
        [Header("Taking a hit")]
        [SerializeField] float m_hurtShakeDuration = 0.35f; // Seconds
        [SerializeField] float m_hurtShakeAmplitude = 2.4f; // Perlin amplitude
        [SerializeField] float m_hurtFreeze = 0.07f; // Hit-stop seconds
        [SerializeField] Color m_hurtVignetteColor = new Color(0.55f, 0.02f, 0.05f); // Ink red
        [SerializeField] float m_hurtVignette = 0.5f; // Vignette peak

        [Header("Erasing an enemy")]
        [SerializeField] float m_killFreeze = 0.09f; // Hit-stop seconds
        [SerializeField] float m_killShakeAmplitude = 1.6f; // Perlin amplitude
        [SerializeField] float m_takedownSlowMo = 0.25f; // Time scale of the stealth takedown
        [SerializeField] float m_takedownSlowMoDuration = 0.35f; // Real seconds of slow motion
        [SerializeField] float m_zoomPunch = -7f; // Field of view change (degrees)

        [Header("Being seen")]
        [SerializeField] Color m_detectedVignetteColor = new Color(0.35f, 0.02f, 0.02f); // Dark red
        [SerializeField] float m_detectedVignette = 0.35f; // Vignette peak

        [Header("Texts")]
        [SerializeField] Color m_goodColor = new Color(1f, 0.86f, 0.35f); // Warm yellow
        [SerializeField] Color m_badColor = new Color(1f, 0.38f, 0.32f); // Red
        [SerializeField] Color m_inkColor = new Color(0.55f, 0.75f, 1f); // Ink blue
        [SerializeField] Color m_heartColor = new Color(1f, 0.45f, 0.55f); // Pink

        PlayerHealth m_health; // Ollie's hearts
        PlayerMovement m_movement; // Ollie's crouch
        WeaponSwitcher m_switcher; // Ollie's weapons
        Transform m_ollieVisual; // Billboard root that squashes
        Vector3 m_ollieScale = Vector3.one; // Its normal size
        readonly Dictionary<MMF_Player, MMF_SquashAndStretch> m_ollieSquashes = new Dictionary<MMF_Player, MMF_SquashAndStretch>(); // Every Ollie squash and its player
        SpriteRenderer m_ollieSprite; // Drawing that flashes

        MMF_Player m_stun, m_hurt, m_death, m_kill, m_takedown, m_detected, m_crouch, m_stand, m_swing, m_penShot, m_pickup, m_bossHit, m_bossImpact, m_bossImpactHeavy, m_bossRoar; // Feel players
        readonly HashSet<EnemyAI> m_hookedEnemies = new HashSet<EnemyAI>(); // Enemies already listened to
        float m_nextScan; // Next search for new enemies
        float m_lastMissPopup; // Avoids spamming the same hint

        /// <summary>The scene's director (null outside the sets).</summary>
        public static GameFeelDirector Instance { get; private set; } // Shortcut for other scripts

        void Awake()
        {
            Instance = this; // Register
            m_health = FindAnyObjectByType<PlayerHealth>(); // Ollie
            if (m_health)
            {
                m_movement = m_health.GetComponent<PlayerMovement>(); // Crouch
                m_switcher = m_health.GetComponent<WeaponSwitcher>(); // Weapons
                m_ollieVisual = m_health.transform.Find("Visual2D"); // Billboard
                if (m_ollieVisual) m_ollieScale = m_ollieVisual.localScale; // Size to go back to
                var body = m_ollieVisual ? m_ollieVisual.Find("Body/Sprite") : null; // Drawing
                if (body) m_ollieSprite = body.GetComponent<SpriteRenderer>(); // Flashes on hits
            }
            BuildPlayers(); // Feel players
            if (!GetComponent<WorldHints>()) gameObject.AddComponent<WorldHints>(); // Takedown hint and z z z
            if (!GetComponent<HUDFeedback>()) gameObject.AddComponent<HUDFeedback>(); // The HUD reacts to hits and pickups
        }

        void OnEnable()
        {
            if (m_health) { m_health.OnHit += HandleHurt; m_health.OnDied += HandleDeath; m_health.OnHeartsChanged += HandleHearts; } // Hits
            if (m_movement) m_movement.OnCrouchChanged += HandleCrouch; // Crouch squash
            if (m_switcher) m_switcher.OnUnarmedAttack += HandleUnarmed; // Tutorial hint
            Weapon.OnAnyAttack += HandleAttack; // Swings and shots
            Weapon.OnAnyAttackFailed += HandleAttackFailed; // Empty pen
            CorrectorMelee.OnTakedown += HandleTakedown; // Stealth erase
            CorrectorMelee.OnMiss += HandleMiss; // Rule broken
            Collectible.OnAnyCollected += HandleCollected; // Pickups
        }

        void OnDisable()
        {
            if (m_health) { m_health.OnHit -= HandleHurt; m_health.OnDied -= HandleDeath; m_health.OnHeartsChanged -= HandleHearts; }
            if (m_movement) m_movement.OnCrouchChanged -= HandleCrouch;
            if (m_switcher) m_switcher.OnUnarmedAttack -= HandleUnarmed;
            Weapon.OnAnyAttack -= HandleAttack;
            Weapon.OnAnyAttackFailed -= HandleAttackFailed;
            CorrectorMelee.OnTakedown -= HandleTakedown;
            CorrectorMelee.OnMiss -= HandleMiss;
            Collectible.OnAnyCollected -= HandleCollected;
        }

        void OnDestroy() { if (Instance == this) Instance = null; } // Unregister

        // Hooks enemies that appear later (boss reinforcements, prefabs spawned by scripts).
        void Update()
        {
            if (Time.unscaledTime < m_nextScan) return; // Not yet
            m_nextScan = Time.unscaledTime + 1f; // Once per second is plenty
            foreach (var enemy in FindObjectsByType<EnemyAI>()) if (m_hookedEnemies.Add(enemy)) HookEnemy(enemy); // New ones only
        }

        // ---------- Gameplay events ----------

        void HandleHurt(DamageInfo info)
        {
            if (m_health && m_health.IsDead) return; // The death feedback plays instead
            Play(m_hurt, m_health.transform.position); // Shake, hit-stop, red vignette, flash
        }

        void HandleDeath() => Play(m_death, m_health.transform.position); // Big shake and lens distortion (no time change: game over freezes)

        void HandleHearts(int hearts)
        {
            if (!m_health || hearts <= 0 || Time.timeSinceLevelLoad < 0.5f) return; // Start of the set or dead
        }

        void HandleCrouch(bool crouching) => Play(crouching ? m_crouch : m_stand, Vector3.zero); // Squash down / stretch up

        void HandleUnarmed()
        {
            if (Time.unscaledTime - m_lastMissPopup < 1.2f) return; // Not every click
            m_lastMissPopup = Time.unscaledTime; // Remember
            Popup("<wiggle>Aún no tienes con qué atacar</wiggle>", m_badColor, 0.75f); // Tutorial hint
        }

        void HandleAttack(Weapon weapon)
        {
            if (weapon is InkPen) Play(m_penShot, Vector3.zero); // Recoil and tiny shake
            else Play(m_swing, Vector3.zero); // Corrector swing squash
        }

        void HandleAttackFailed(Weapon weapon)
        {
            if (!(weapon is InkPen) || Time.unscaledTime - m_lastMissPopup < 1f) return; // Only the empty pen, not every click
            m_lastMissPopup = Time.unscaledTime;
            Popup("<shake>¡Sin tinta!</shake>", m_inkColor, 0.85f); // Find an inkwell
        }

        void HandleTakedown(Transform target, Vector3 point)
        {
            Play(m_takedown, point); // Hit-stop, slow motion, zoom punch, lens bump
            if (target && (target.GetComponent<BossCopy>() || (target.TryGetComponent(out BossReplacement boss) && boss.InkFight))) return; // New boss fight: it says its own words
            FeelPopups.Show("<bounce>¡Borrado!</bounce>", point + Vector3.up * 1.2f, m_goodColor, 1.1f); // Reward
        }

        void HandleMiss(Transform target, MeleeMissReason reason)
        {
            if (reason == MeleeMissReason.Nothing) return; // Air swing: the swing squash is enough
            if (Time.unscaledTime - m_lastMissPopup < 1.6f) return; // Not every click (the last one is still on screen)
            m_lastMissPopup = Time.unscaledTime;
            if (target && target.TryGetComponent(out BossReplacement boss) && boss.InkFight) { ScreenToast.Show("Primero <wave>mánchalo</wave> con tinta", m_inkColor, 2.4f); return; } // New boss fight: the ink opens it
            string text = reason == MeleeMissReason.Seen ? "<shake>¡Te vio!</shake>" // Already chasing her
                        : reason == MeleeMissReason.NotFromBehind ? "<wave>¡Por detrás!</wave>" // Facing it
                        : "<wave>¡Agáchate!</wave> <size=70%>(C o Espacio)</size>"; // Standing up
            Vector3 at = target ? target.position + Vector3.up * 2.2f : m_health.transform.position + Vector3.up * 2.2f; // Above the enemy
            FeelPopups.Show("<shake><size=160%>!</size></shake>", at, m_badColor, 1.1f, 1.2f); // Mark on the enemy
            ScreenToast.Show(text, m_badColor, 2.6f); // Why, big on the screen (05/12: the floating text could not be read)
        }

        void HandleCollected(Collectible item, GameObject player)
        {
            Vector3 at = item.transform.position + Vector3.up * 1.4f; // Above the pickup
            Play(m_pickup, at); // Ollie pops
            if (item is InkPickup) FeelPopups.Show("<bounce>+ tinta</bounce>", at, m_inkColor); // Ink
            else if (item is HeartPickup) FeelPopups.Show("<bounce>+1 <size=120%>♥</size></bounce>", at, m_heartColor); // Heart
        }

        // ---------- Enemies ----------

        // Listens to one enemy: "!" when it sees her, a hit when it is erased.
        void HookEnemy(EnemyAI enemy)
        {
            Transform visual = enemy.transform.Find("Visual2D"); // Billboard of the enemy
            MMF_Player squash = BuildEnemySquash(enemy, visual); // Its own squash and ink tint
            var boss = enemy as BossReplacement; // The final boss
            if (boss) boss.OnHealthChanged += (hp, max) => { Play(m_bossHit, boss.transform.position); Play(squash, boss.transform.position); }; // Boss hit
            if (boss) boss.OnStunned += seconds => // Boss hypnotized by a memory: the camera leans in so it reads
            {
                Play(m_stun, boss.transform.position); // Zoom, lens, aberration, slow motion
                if (!boss.InkFight) ScreenToast.Show("<wiggle>¡Aturdido!</wiggle>  ¡Bórralo con el <bounce>corrector</bounce>!", m_goodColor, 3f); // What to do now, big on the screen (05/12)
            };
            enemy.OnStaggered += () => // Corrector hit without stealth: it freezes, one more erases it (08/12)
            {
                Play(squash, enemy.transform.position); // Squash and ink tint
                Play(m_kill, enemy.transform.position); // Hit-stop and shake
                FeelPopups.Show("<shake>¡Otro golpe!</shake>", enemy.transform.position + Vector3.up * 2.2f, m_goodColor, 1.1f); // What to do now
            };
            enemy.OnStateChanged += state =>
            {
                if (!enemy) return; // Destroyed
                Vector3 head = enemy.transform.position + Vector3.up * 2.4f; // Above its head
                if (state == EnemyState.Chase)
                {
                    Play(m_detected, enemy.transform.position); // Dark pulse and small zoom
                    FeelPopups.Show("<shake><size=160%>!</size></shake>", head, m_badColor, 1.2f); // Seen
                }
                else if (state == EnemyState.Dead)
                {
                    Play(squash, enemy.transform.position); // Squash and ink tint before it flattens
                    Play(m_kill, enemy.transform.position); // Hit-stop and shake
                }
            };
        }

        // Squash of the enemy drawing plus an ink tint on every part of its rig.
        MMF_Player BuildEnemySquash(EnemyAI enemy, Transform visual)
        {
            var go = new GameObject("Feel · Enemy hit"); // Player holder
            go.transform.SetParent(enemy.transform, false); // Dies with the enemy
            var p = NewPlayer(go); // Feel player
            if (visual)
            {
                var squash = (MMF_SquashAndStretch)p.AddFeedback(typeof(MMF_SquashAndStretch)); // Wet paper squash
                squash.SquashAndStretchTarget = visual;
                squash.AnimateScaleDuration = 0.25f;
                squash.RemapCurveZero = 1f; squash.RemapCurveOne = 1.6f;
                foreach (var sr in visual.GetComponentsInChildren<SpriteRenderer>()) // Every drawn part
                {
                    if (!sr.enabled || !sr.gameObject.activeInHierarchy) continue; // Hidden placeholders
                    var tint = (MMF_SpriteRenderer)p.AddFeedback(typeof(MMF_SpriteRenderer)); // Ink stain
                    tint.BoundSpriteRenderer = sr;
                    tint.Mode = MMF_SpriteRenderer.Modes.ToDestinationColorAndBack;
                    tint.ToDestinationColor = new Color(0.25f, 0.3f, 0.6f); // Ink blue
                    tint.Duration = 0.3f;
                }
            }
            p.Initialization(); // Ready
            return p;
        }

        // ---------- Building the players ----------

        void BuildPlayers()
        {
            // Taking a hit: camera shake, hit-stop, red vignette, chromatic aberration, Ollie flashes red and squashes.
            m_hurt = NewPlayer(Holder("Feel · Hurt"));
            AddShake(m_hurt, m_hurtShakeDuration, m_hurtShakeAmplitude, 32f);
            AddFreeze(m_hurt, m_hurtFreeze);
            AddVignette(m_hurt, 0.45f, m_hurtVignette, m_hurtVignetteColor);
            AddChromatic(m_hurt, 0.3f, 0.9f);
            AddOllieFlash(m_hurt, new Color(1f, 0.35f, 0.35f), 0.35f);
            AddOllieSquash(m_hurt, 0.22f, 0.7f);
            m_hurt.Initialization();

            // Being erased: long shake, strong vignette, lens distortion. No time change (the game over freezes the game itself).
            m_death = NewPlayer(Holder("Feel · Death"));
            AddShake(m_death, 0.7f, 4f, 25f);
            AddVignette(m_death, 1.2f, 0.65f, Color.black);
            AddChromatic(m_death, 0.9f, 1f);
            AddLens(m_death, 0.9f, -0.45f);
            m_death.Initialization();

            // Any enemy erased: short hit-stop and shake.
            m_kill = NewPlayer(Holder("Feel · Kill"));
            AddFreeze(m_kill, m_killFreeze * 0.6f);
            AddShake(m_kill, 0.22f, m_killShakeAmplitude * 0.7f, 35f);
            m_kill.Initialization();

            // Stealth takedown: hit-stop, then a moment of slow motion, zoom punch and a lens bump.
            m_takedown = NewPlayer(Holder("Feel · Takedown"));
            AddFreeze(m_takedown, m_killFreeze);
            AddShake(m_takedown, 0.3f, m_killShakeAmplitude, 30f);
            AddZoom(m_takedown, m_zoomPunch, 0.4f);
            AddLens(m_takedown, 0.45f, -0.3f);
            AddChromatic(m_takedown, 0.35f, 0.6f);
            var slow = (MMF_TimescaleModifier)m_takedown.AddFeedback(typeof(MMF_TimescaleModifier)); // Slow motion after the freeze
            slow.Label = "Slow motion";
            slow.Mode = MMF_TimescaleModifier.Modes.Shake;
            slow.TimeScale = m_takedownSlowMo;
            slow.TimeScaleDuration = m_takedownSlowMoDuration;
            slow.TimeScaleLerp = true;
            slow.TimescaleLerpMode = MMTimeScaleLerpModes.Speed;
            slow.TimeScaleLerpSpeed = 12f;
            slow.Timing.InitialDelay = m_killFreeze + 0.01f; // Right after the hit-stop
            slow.Timing.TimescaleMode = TimescaleModes.Unscaled;
            m_takedown.Initialization();

            // Seen by an enemy: dark pulse and a small zoom.
            m_detected = NewPlayer(Holder("Feel · Detected"));
            AddVignette(m_detected, 0.6f, m_detectedVignette, m_detectedVignetteColor);
            AddZoom(m_detected, -3.5f, 0.35f);
            AddShake(m_detected, 0.15f, 0.6f, 20f);
            m_detected.Initialization();

            // Crouch / stand: squash and stretch of Ollie's drawing.
            m_crouch = NewPlayer(Holder("Feel · Crouch"));
            AddOllieSquash(m_crouch, 0.18f, 0.82f);
            m_crouch.Initialization();
            m_stand = NewPlayer(Holder("Feel · Stand"));
            AddOllieSquash(m_stand, 0.18f, 1.15f);
            m_stand.Initialization();

            // Corrector swing: quick stretch.
            m_swing = NewPlayer(Holder("Feel · Swing"));
            AddOllieSquash(m_swing, 0.16f, 1.12f);
            m_swing.Initialization();

            // Pen shot: recoil squash and a tiny shake.
            m_penShot = NewPlayer(Holder("Feel · Pen shot"));
            AddOllieSquash(m_penShot, 0.15f, 0.88f);
            AddShake(m_penShot, 0.08f, 0.5f, 40f);
            m_penShot.Initialization();

            // Pickup: Ollie pops and the camera leans in a little.
            m_pickup = NewPlayer(Holder("Feel · Pickup"));
            AddOllieSquash(m_pickup, 0.25f, 1.2f);
            AddZoom(m_pickup, -2f, 0.25f);
            m_pickup.Initialization();

            // Boss stunned: big zoom in, lens bulge, aberration and a short slow motion.
            m_stun = NewPlayer(Holder("Feel · Boss stunned"));
            AddShake(m_stun, 0.35f, 2.2f, 22f);
            AddZoom(m_stun, -11f, 1.1f);
            AddLens(m_stun, 0.9f, -0.4f);
            AddChromatic(m_stun, 0.8f, 1f);
            AddVignette(m_stun, 1.1f, 0.35f, new Color(0.2f, 0.25f, 0.55f));
            var stunSlow = (MMF_TimescaleModifier)m_stun.AddFeedback(typeof(MMF_TimescaleModifier));
            stunSlow.Mode = MMF_TimescaleModifier.Modes.Shake; stunSlow.TimeScale = 0.4f; stunSlow.TimeScaleDuration = 0.5f;
            stunSlow.TimeScaleLerp = true; stunSlow.TimescaleLerpMode = MMTimeScaleLerpModes.Speed; stunSlow.TimeScaleLerpSpeed = 10f;
            stunSlow.Timing.TimescaleMode = TimescaleModes.Unscaled;
            m_stun.Initialization();

            // Boss hit: heavy shake and chromatic aberration.
            m_bossHit = NewPlayer(Holder("Feel · Boss hit"));
            AddFreeze(m_bossHit, 0.08f);
            AddShake(m_bossHit, 0.4f, 3f, 28f);
            AddChromatic(m_bossHit, 0.4f, 1f);
            m_bossHit.Initialization();

            // 05/12 boss fight (BossMoveset): a swing or spear landing, a hit on Ollie or a charge into a wall, the roar between phases.
            m_bossImpact = NewPlayer(Holder("Feel · Boss impact"));
            AddShake(m_bossImpact, 0.18f, 1.2f, 30f);
            m_bossImpact.Initialization();
            m_bossImpactHeavy = NewPlayer(Holder("Feel · Boss impact heavy"));
            AddFreeze(m_bossImpactHeavy, 0.06f);
            AddShake(m_bossImpactHeavy, 0.35f, 2.6f, 26f);
            AddChromatic(m_bossImpactHeavy, 0.3f, 0.7f);
            m_bossImpactHeavy.Initialization();
            m_bossRoar = NewPlayer(Holder("Feel · Boss roar"));
            AddShake(m_bossRoar, 1.1f, 2.2f, 18f);
            AddZoom(m_bossRoar, -5f, 0.8f);
            AddChromatic(m_bossRoar, 0.9f, 0.8f);
            AddVignette(m_bossRoar, 1.2f, 0.4f, new Color(0.55f, 0.08f, 0.1f));
            m_bossRoar.Initialization();
        }

        GameObject Holder(string name)
        {
            var go = new GameObject(name); // One object per player (MMF_Player is one per GameObject)
            go.transform.SetParent(transform, false); // Under the director
            return go;
        }

        static MMF_Player NewPlayer(GameObject go)
        {
            var p = go.AddComponent<MMF_Player>(); // Feel player
            p.InitializationMode = MMFeedbacks.InitializationModes.Script; // Built here, initialized here
            p.CanPlayWhileAlreadyPlaying = true; // Hits can overlap
            return p;
        }

        // Camera shake through MMCinemachineCameraShaker on the gameplay Cinemachine camera.
        static void AddShake(MMF_Player p, float duration, float amplitude, float frequency)
        {
            var f = (MMF_CameraShake)p.AddFeedback(typeof(MMF_CameraShake));
            f.CameraShakeProperties = new MMCameraShakeProperties(duration, amplitude, frequency);
            f.Timing.TimescaleMode = TimescaleModes.Unscaled; // Shakes even during hit-stop
        }

        // Hit-stop (needs MMTimeManager in the scene).
        static void AddFreeze(MMF_Player p, float duration)
        {
            var f = (MMF_FreezeFrame)p.AddFeedback(typeof(MMF_FreezeFrame));
            f.FreezeFrameDuration = duration;
        }

        // Field of view punch through MMCinemachineZoom.
        static void AddZoom(MMF_Player p, float fovDelta, float duration)
        {
            var f = (MMF_CameraZoom)p.AddFeedback(typeof(MMF_CameraZoom));
            f.ZoomMode = MMCameraZoomModes.For;
            f.RelativeFieldOfView = true; // Relative to the current lens
            f.ZoomFieldOfView = fovDelta;
            f.ZoomTransitionDuration = 0.06f;
            f.ZoomDuration = duration;
            f.Timing.TimescaleMode = TimescaleModes.Unscaled;
        }

        static void AddVignette(MMF_Player p, float duration, float peak, Color color)
        {
            var f = (MMF_Vignette_URP)p.AddFeedback(typeof(MMF_Vignette_URP));
            f.Duration = duration;
            f.RemapIntensityZero = 0f; f.RemapIntensityOne = peak;
            f.InterpolateColor = true; f.TargetColor = color;
            f.Timing.TimescaleMode = TimescaleModes.Unscaled;
        }

        static void AddChromatic(MMF_Player p, float duration, float peak)
        {
            var f = (MMF_ChromaticAberration_URP)p.AddFeedback(typeof(MMF_ChromaticAberration_URP));
            f.Duration = duration;
            f.RemapIntensityZero = 0f; f.RemapIntensityOne = peak;
            f.Timing.TimescaleMode = TimescaleModes.Unscaled;
        }

        static void AddLens(MMF_Player p, float duration, float peak)
        {
            var f = (MMF_LensDistortion_URP)p.AddFeedback(typeof(MMF_LensDistortion_URP));
            f.Duration = duration;
            f.RemapIntensityZero = 0f; f.RemapIntensityOne = peak;
            f.Timing.TimescaleMode = TimescaleModes.Unscaled;
        }

        // Squash (value below 1) or stretch (above 1) of Ollie's billboard.
        void AddOllieSquash(MMF_Player p, float duration, float peak)
        {
            if (!m_ollieVisual) return; // No Ollie in this scene
            var f = (MMF_SquashAndStretch)p.AddFeedback(typeof(MMF_SquashAndStretch));
            m_ollieSquashes[p] = f; // Restarted from the normal size in Play
            f.SquashAndStretchTarget = m_ollieVisual;
            f.AnimateScaleDuration = duration;
            f.RemapCurveZero = 1f; f.RemapCurveOne = peak;
            f.AnimateCurve = new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.35f, 1f), new Keyframe(1, 0));
            f.Mode = MMF_SquashAndStretch.Modes.Absolute;
            f.Timing.TimescaleMode = TimescaleModes.Unscaled;
        }

        // Color flash of Ollie's drawing.
        void AddOllieFlash(MMF_Player p, Color color, float duration)
        {
            if (!m_ollieSprite) return; // No drawing
            var f = (MMF_SpriteRenderer)p.AddFeedback(typeof(MMF_SpriteRenderer));
            f.BoundSpriteRenderer = m_ollieSprite;
            f.Mode = MMF_SpriteRenderer.Modes.ToDestinationColorAndBack;
            f.ToDestinationColor = color;
            f.Duration = duration;
            f.Timing.TimescaleMode = TimescaleModes.Unscaled;
        }

        // Plays a Feel player (null-safe).
        void Play(MMF_Player p, Vector3 position)
        {
            if (!p) return; // Not built
            if (m_ollieSquashes.ContainsKey(p)) ResetOllieSquash(); // One squash at a time
            p.PlayFeedbacks(position, 1f); // Go
        }

        // Stops the squashes still playing and gives Ollie her normal size back. Feel starts each squash from the current size,
        // so overlapping ones (spamming crouch) piled up and left her flat.
        void ResetOllieSquash()
        {
            foreach (var squash in m_ollieSquashes.Values) squash.Stop(Vector3.zero); // Interrupt
            if (m_ollieVisual) m_ollieVisual.localScale = m_ollieScale; // Normal size
        }

        void Popup(string text, Color color, float scale)
        {
            ScreenToast.Show(text, color, 2.4f); // Big on the screen (05/12: the floating text above Ollie could not be read)
        }

        /// <summary>Plays a short "something happened here" punch (used by cinematics and the tutorial).</summary>
        public void PunchAt(Vector3 position) => Play(m_pickup, position); // Reuse the pickup punch

        /// <summary>Boss fight: a blow lands (heavy = it hit Ollie or slammed a wall).</summary>
        public void BossImpact(Vector3 position, bool heavy) => Play(heavy ? m_bossImpactHeavy : m_bossImpact, position);

        /// <summary>Boss fight: the roar between phases.</summary>
        public void BossRoar(Vector3 position) => Play(m_bossRoar, position);
    }
}
