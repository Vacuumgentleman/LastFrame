using System.Collections.Generic; // HashSet, Dictionary, List
using LastFrame.Collectibles; // Collectible, MemoryTape, HeartPickup, InkPickup
using LastFrame.Core; // NoiseEvents, GameOverSequence, SetTimer, DamageInfo
using LastFrame.Enemies; // EnemyAI, BossReplacement, CameraAlarm, CameraInkBlind
using LastFrame.Level; // SetDoor, BossProjector
using LastFrame.Player; // PlayerMovement, PlayerHealth
using LastFrame.Props; // CrunchyFloor, NoisyProp
using LastFrame.Weapons; // Weapon, InkPen, CorrectorMelee, WeaponSwitcher
using UnityEngine; // MonoBehaviour, AudioSource
using UnityEngine.SceneManagement; // sceneLoaded

namespace LastFrame.Audio // Sound of Last Frame
{
    /// <summary>Ids of every sound GameAudio plays (entries of the SoundLibrary).</summary>
    public static class SoundIds
    {
        public const string StepFloor = "ollie.step.floor", StepWood = "ollie.step.wood", StepCarpet = "ollie.step.carpet"; // Ollie's steps
        public const string Crouch = "ollie.crouch", StandUp = "ollie.standup", Hurt = "ollie.hurt", Bleed = "ollie.bleed", Erased = "ollie.erased"; // Ollie
        public const string PenShot = "weapon.pen.shot", PenEmpty = "weapon.pen.empty", InkSplat = "weapon.ink.splat", CorrectorSwing = "weapon.corrector.swing", WeaponSwitch = "weapon.switch"; // Weapons
        public const string WeaponFound = "weapon.found", CorrectorMiss = "weapon.corrector.miss"; // Weapon picked up, corrector missed (09/12)
        public const string PickInk = "pickup.ink", PickHeart = "pickup.heart", PickTape = "pickup.tape"; // Pickups
        public const string EnemyStep = "enemy.step", EnemySuspicious = "enemy.suspicious", EnemyAlert = "enemy.alert", EnemyLost = "enemy.lost", EnemyAttack = "enemy.attack", EnemyErased = "enemy.erased"; // Guards
        public const string CamAlarm = "camera.alarm", CamBlinded = "camera.blinded", CamRecovered = "camera.recovered"; // Cameras
        public const string FloorGlass = "floor.glass", FloorFilm = "floor.film", FloorBubble = "floor.bubble"; // Crunchy floors
        public const string PropCans = "prop.cans", PropBottles = "prop.bottles", PropReels = "prop.reels", PropBox = "prop.box", PropBin = "prop.bin"; // Props that fall or get pushed
        public const string DoorLocked = "door.locked", DoorUnlock = "door.unlock", DoorExit = "door.exit", Projector = "projector.play"; // Set
        public const string TimerTick = "timer.tick", TimerWarning = "timer.warning", TimerUp = "timer.up"; // Countdown
        public const string BossPhase = "boss.phase", BossStunned = "boss.stunned", BossHit = "boss.hit", BossDefeated = "boss.defeated", BossReinforcements = "boss.reinforcements"; // El Reemplazo
        public const string BossAppears = "boss.appears", BossAttack = "boss.attack", BossDash = "boss.dash"; // Intro shot, spear sweep, charge (09/12)
        public const string SetAlarm = "set.alarm"; // Alarm bell hit with ink (InkSwitch, 09/12)
        public const string UiClick = "ui.click", GameOver = "ui.gameover", NextText = "ui.nexttext"; // Interface (next text: story cinematics)
    }

    /// <summary>
    /// The game's sound manager. Creates itself when the game starts (no prefab to place) and survives scene changes.
    /// It listens to the events the gameplay scripts already raise (pickups, hits, enemy states, cameras, doors, timer, boss...)
    /// and plays the clips of the SoundLibrary (Audio/Resources). Music: menu, stealth with a chase layer that fades in while
    /// a guard chases Ollie, and boss; plus the studio ambience in the sets. Sounds in the world fade with distance from Ollie
    /// and pan left/right on screen (the camera is far above, so plain 3D audio would make everything faint).
    /// All clips are placeholders: replace them in the SoundLibrary asset.
    /// </summary>
    public class GameAudio : MonoBehaviour // Sound manager
    {
        public static GameAudio Instance { get; private set; } // The one manager
        readonly Queue<string> m_recent = new Queue<string>(); // Last sounds played (debug)
        /// <summary>The last 150 sounds played, oldest first (debug and tests).</summary>
        public IEnumerable<string> Recent => m_recent;
        const string LibraryPath = "SoundLibrary"; // Resources/SoundLibrary.asset

        /// <summary>Music volume 0-1 (saved). Shortcut to VolumeSettings (options and pause menus).</summary>
        public static float MusicVolume { get => VolumeSettings.Get(VolumeChannel.Music); set => VolumeSettings.Set(VolumeChannel.Music, value); } // Same PlayerPrefs key as before
        /// <summary>Effects volume 0-1 (saved). Shortcut to VolumeSettings (options and pause menus).</summary>
        public static float SfxVolume { get => VolumeSettings.Get(VolumeChannel.Sfx); set => VolumeSettings.Set(VolumeChannel.Sfx, value); } // Same PlayerPrefs key as before

        [SerializeField] SoundLibrary m_library; // Loaded from Resources when created automatically
        [SerializeField] int m_voices = 24; // Effects playing at once
        [SerializeField] float m_fullVolumeDistance = 6f; // Closer than this to Ollie: full volume
        [SerializeField] float m_silentDistance = 22f; // Farther than this: not heard
        [SerializeField] float m_panWidth = 12f; // Meters to the side for a full left/right pan
        [SerializeField] float m_musicFade = 1.2f; // Seconds for music changes
        [SerializeField] float m_enemyStepRange = 12f; // Guards' steps are only played this close to Ollie

        readonly List<AudioSource> m_pool = new List<AudioSource>(); // Effect voices
        int m_next; // Round-robin voice
        AudioSource m_musicA, m_musicChase, m_ambience; // Loops
        float m_musicTarget, m_chaseTarget, m_ambienceTarget; // Fade targets (0-1 of their volume)
        Transform m_ollie; PlayerMovement m_movement; // Ollie (steps, distance)
        readonly HashSet<Object> m_hooked = new HashSet<Object>(); // Objects already listened to
        readonly Dictionary<EnemyAI, EnemyState> m_enemyStates = new Dictionary<EnemyAI, EnemyState>(); // Last state per guard
        readonly Dictionary<EnemyAI, float> m_enemyStepTimers = new Dictionary<EnemyAI, float>(); // Guards' step timers
        float m_nextScan; // Next look for new objects (reinforcements, runtime UI)
        float m_sceneStart; // Time the scene loaded (ignore set-up events)
        int m_lastTick = -1; // Last countdown second that ticked
        bool m_gameOver; // Music stopped for the game over
        bool m_chaseEnabled; // This scene has the chase layer

        // Creates the manager before the first scene starts.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            if (Instance) return; // Already there
            var library = Resources.Load<SoundLibrary>(LibraryPath); // The sound table
            if (!library) { Debug.LogWarning("[GameAudio] No SoundLibrary in Resources: the game has no sound."); return; }
            var go = new GameObject("GameAudio"); // Lives in DontDestroyOnLoad
            go.AddComponent<GameAudio>().m_library = library;
        }

        // Builds the voices and the music players.
        void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; } // Only one
            Instance = this; DontDestroyOnLoad(gameObject);
            for (int i = 0; i < m_voices; i++) m_pool.Add(NewSource("Voz " + i, false)); // Effects
            m_musicA = NewSource("Música", true); m_musicChase = NewSource("Música persecución", true); m_ambience = NewSource("Ambiente", true); // Loops
            SceneManager.sceneLoaded += HandleSceneLoaded; // Music and hooks per scene
            Collectible.OnAnyCollected += HandleCollected; // Static events: once for the whole game
            NoiseEvents.OnPointNoise += HandlePointNoise;
            Weapon.OnAnyAttack += HandleAttack; Weapon.OnAnyAttackFailed += HandleAttackFailed;
            CameraAlarm.OnAnyAlarm += HandleCameraAlarm;
            CorrectorMelee.OnMiss += HandleMeleeMiss; // Air swing or stealth rule broken
            OllieFootsteps.OnStep += HandleOllieStep; // Her feet
        }

        // Sends each source to its mixer group and applies the saved volumes (Start: the library is set after Awake, and the mixer ignores SetFloat in Awake).
        void Start()
        {
            if (!m_library) return; // No sounds
            foreach (var voice in m_pool) voice.outputAudioMixerGroup = m_library.sfxGroup; // Effects and UI
            m_ambience.outputAudioMixerGroup = m_library.sfxGroup; // Ambience follows the SFX slider
            m_musicA.outputAudioMixerGroup = m_library.musicGroup; m_musicChase.outputAudioMixerGroup = m_library.musicGroup; // Music slider
            VolumeSettings.Bind(m_library.mixer); // Saved Master/Music/SFX into the mixer (null = code fallback)
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            SceneManager.sceneLoaded -= HandleSceneLoaded; Collectible.OnAnyCollected -= HandleCollected; NoiseEvents.OnPointNoise -= HandlePointNoise;
            Weapon.OnAnyAttack -= HandleAttack; Weapon.OnAnyAttackFailed -= HandleAttackFailed; CameraAlarm.OnAnyAlarm -= HandleCameraAlarm;
            CorrectorMelee.OnMiss -= HandleMeleeMiss;
            OllieFootsteps.OnStep -= HandleOllieStep;
            Instance = null;
        }

        AudioSource NewSource(string name, bool loop)
        {
            var child = new GameObject(name); child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>(); source.playOnAwake = false; source.loop = loop; source.spatialBlend = 0f; // 2D: panned by hand
            return source;
        }

        // ---------- Playback ----------

        /// <summary>True when the library has clips for this id (lets callers keep an older sound as a fallback).</summary>
        public bool Has(string id) => m_library && m_library.Get(id) != null;

        /// <summary>Plays a library sound. With a position it fades with distance from Ollie and pans (if the entry is spatial).</summary>
        public void Play(string id, Vector3? position = null, float volume = 1f, float pitch = 1f)
        {
            var sound = m_library ? m_library.Get(id) : null; if (sound == null) return; // Not in the library yet
            float distanceGain = 1f, pan = 0f;
            if (position.HasValue && sound.spatial > 0f && m_ollie) // Placed in the world
            {
                Vector3 offset = position.Value - m_ollie.position; offset.y = 0f;
                float fade = 1f - Mathf.InverseLerp(m_fullVolumeDistance, m_silentDistance, offset.magnitude); // 1 near, 0 far
                distanceGain = Mathf.Lerp(1f, fade * fade, sound.spatial); // Quadratic fade feels natural
                var cam = Camera.main; if (cam) { Vector3 right = cam.transform.right; right.y = 0f; pan = Mathf.Clamp(Vector3.Dot(offset, right.normalized) / m_panWidth, -1f, 1f) * sound.spatial * 0.8f; }
            }
            float finalVolume = sound.volume * volume * distanceGain * VolumeSettings.FallbackGain(VolumeChannel.Sfx); if (finalVolume < 0.01f) return; // Inaudible (the mixer applies the player's volume)
            var source = m_pool[m_next]; m_next = (m_next + 1) % m_pool.Count; // Oldest voice
            source.clip = sound.clips[Random.Range(0, sound.clips.Length)]; // Random variation
            source.volume = finalVolume; source.panStereo = pan;
            source.pitch = pitch * (1f + Random.Range(-sound.pitchJitter, sound.pitchJitter));
            source.Play();
            m_recent.Enqueue($"{Time.time:0.00} {id} vol {finalVolume:0.00} pan {pan:0.00}"); if (m_recent.Count > 150) m_recent.Dequeue(); // Debug history
        }

        // ---------- Scenes and music ----------

        void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!m_library) return; // No sounds
            m_sceneStart = Time.unscaledTime; m_gameOver = false; m_lastTick = -1; m_ollie = null; m_movement = null;
            m_hooked.Clear(); m_enemyStates.Clear(); m_enemyStepTimers.Clear(); m_nextScan = 0f; // Everything here is new
            MusicPitch = 1f; // Normal
            bool gameplay = FindAnyObjectByType<PlayerMovement>() != null; // A set (Ollie is in it)
            bool boss = FindAnyObjectByType<BossReplacement>() != null; // El Reemplazo's set
            string name = scene.name;
            AudioClip music = null;
            if (gameplay) music = boss && m_library.musicBoss ? m_library.musicBoss : m_library.musicStealth; // Sets
            else if (name.Contains("MainMenu") || name.Contains("Prologue") || name.Contains("Results") || name.Contains("Credits") || name.Contains("Ending")) music = m_library.musicMenu; // Menus and story
            SetLoop(m_musicA, music, ref m_musicTarget); // Splash and game over screen: silence
            m_chaseEnabled = gameplay && !boss && m_library.musicChase; m_chaseTarget = 0f; // Chase layer: starts silent, Update brings it in
            if (m_chaseEnabled) m_musicChase.clip = m_library.musicChase;
            SetLoop(m_ambience, gameplay ? m_library.ambienceStudio : null, ref m_ambienceTarget);
            ScanScene(); // Listen to this scene's objects
        }

        /// <summary>Speed and pitch of the music (1 = normal). Goes back to 1 in every scene.</summary>
        public float MusicPitch { get => m_musicA.pitch; set => m_musicA.pitch = value; } // Boss fight acts

        // Starts a loop (or keeps it if it is the same clip) and sets its fade target.
        void SetLoop(AudioSource source, AudioClip clip, ref float target)
        {
            target = clip ? 1f : 0f;
            if (!clip) return; // Fades out in Update
            if (source.clip == clip && source.isPlaying) return; // Same track: keep playing (menu -> credits)
            source.clip = clip; source.volume = 0f; source.Play();
        }

        // ---------- Every frame: fades, chase layer, steps, new objects ----------

        void Update()
        {
            if (!m_library) return; // Added by hand without a library
            float step = Time.unscaledDeltaTime / Mathf.Max(0.05f, m_musicFade); // Fade speed
            bool chased = false; foreach (var kv in m_enemyStates) if (kv.Key && kv.Key.State == EnemyState.Chase) { chased = true; break; } // Someone chases her
            m_chaseTarget = m_chaseEnabled && chased && !m_gameOver ? 1f : 0f; // Layer only in sets that have one
            if (m_chaseTarget > 0f && !m_musicChase.isPlaying) // Starts (again) in beat with the stealth music
            {
                m_musicChase.volume = 0f; m_musicChase.Play();
                if (m_musicA.isPlaying && m_musicA.clip && m_musicA.clip.samples == m_musicChase.clip.samples) m_musicChase.timeSamples = m_musicA.timeSamples; // Same length: same bar
            }
            float music = m_library.musicVolume * VolumeSettings.FallbackGain(VolumeChannel.Music); // Player volume is in the mixer (code only without it)
            Fade(m_musicA, m_musicTarget * music * (m_chaseTarget > 0f ? 0.55f : 1f), step); // Stealth music dips under the chase layer
            Fade(m_musicChase, m_chaseTarget * music, step * 2f); // Chase comes in fast, stops when faded out
            Fade(m_ambience, m_ambienceTarget * m_library.ambienceVolume * VolumeSettings.FallbackGain(VolumeChannel.Sfx), step); // SFX group

            if (Time.unscaledTime >= m_nextScan) { m_nextScan = Time.unscaledTime + 1f; ScanScene(); } // Reinforcements, runtime buttons
            UpdateEnemySteps();
        }

        static void Fade(AudioSource source, float target, float step)
        {
            source.volume = Mathf.MoveTowards(source.volume, target, step);
            if (source.isPlaying && target <= 0f && source.volume <= 0.001f) source.Stop(); // Fully faded out
        }

        // Ollie's footsteps, when a foot lands (crouching steps also sound, softly), floor from the ground under her.
        void HandleOllieStep()
        {
            if (!m_movement || m_gameOver) return; // No Ollie
            bool run = m_movement.IsRunning, crouch = m_movement.IsCrouching;
            string floor = FloorTag(m_ollie.position);
            string id = floor == "Wood" ? SoundIds.StepWood : floor == "Carpet" ? SoundIds.StepCarpet : SoundIds.StepFloor;
            float volume = crouch ? (floor == "Wood" ? 0.45f : 0.25f) : run ? 1f : 0.6f; // Same rule as the noise: crouching on wood still creaks
            Play(id, null, volume, run ? 1.08f : crouch ? 0.92f : 1f);
        }

        // Soft steps of the guards close to Ollie: hearing them coming is part of the stealth.
        void UpdateEnemySteps()
        {
            if (!m_ollie || m_gameOver) return;
            var keys = ListPool; keys.Clear(); keys.AddRange(m_enemyStepTimers.Keys);
            foreach (var enemy in keys)
            {
                if (!enemy || enemy.State == EnemyState.Dead) continue;
                var agent = enemy.GetComponent<UnityEngine.AI.NavMeshAgent>(); if (!agent) continue;
                float speed = agent.velocity.magnitude; float t = m_enemyStepTimers[enemy] - Time.deltaTime;
                if (speed > 0.3f && t <= 0f && (enemy.transform.position - m_ollie.position).sqrMagnitude < m_enemyStepRange * m_enemyStepRange)
                {
                    t = enemy.State == EnemyState.Chase ? 0.3f : 0.55f; // Faster when chasing
                    Play(SoundIds.EnemyStep, enemy.transform.position, enemy.State == EnemyState.Chase ? 1f : 0.7f);
                }
                m_enemyStepTimers[enemy] = speed > 0.3f ? t : 0.2f;
            }
        }
        static readonly List<EnemyAI> ListPool = new List<EnemyAI>(); // No allocation per frame

        static readonly RaycastHit[] s_floorHits = new RaycastHit[8];
        static string FloorTag(Vector3 position)
        {
            int n = Physics.RaycastNonAlloc(position + Vector3.up * 0.4f, Vector3.down, s_floorHits, 1.5f, ~0, QueryTriggerInteraction.Ignore);
            string tag = null; float best = float.MaxValue;
            for (int i = 0; i < n; i++) { var c = s_floorHits[i].collider; if (c is CharacterController || c.attachedRigidbody) continue; if (s_floorHits[i].distance < best) { best = s_floorHits[i].distance; tag = c.tag; } } // Closest floor that is not her or a prop
            return tag;
        }

        // ---------- Hooks to scene objects ----------

        bool Hook(Object o) => o && m_hooked.Add(o); // True the first time

        void ScanScene()
        {
            if (!m_ollie) { m_movement = FindAnyObjectByType<PlayerMovement>(); if (m_movement) { m_ollie = m_movement.transform; } }
            if (Hook(m_movement)) m_movement.OnCrouchChanged += c => { if (Time.timeSinceLevelLoad > 0.5f) Play(c ? SoundIds.Crouch : SoundIds.StandUp); };
            foreach (var health in FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None)) if (Hook(health))
            {
                health.OnHit += _ => Play(SoundIds.Hurt);
                health.OnBleedingChanged += b => { if (b) Play(SoundIds.Bleed); };
                health.OnDied += () => Play(SoundIds.Erased);
            }
            foreach (var switcher in FindObjectsByType<WeaponSwitcher>(FindObjectsSortMode.None)) if (Hook(switcher))
                switcher.OnWeaponChanged += _ => { if (Time.timeSinceLevelLoad > 0.5f) Play(SoundIds.WeaponSwitch); }; // Not the one set at the start
            foreach (var enemy in FindObjectsByType<EnemyAI>(FindObjectsSortMode.None)) if (Hook(enemy)) HookEnemy(enemy);
            foreach (var blind in FindObjectsByType<CameraInkBlind>(FindObjectsSortMode.None)) if (Hook(blind))
            {
                var b = blind; blind.OnBlinded += () => Play(SoundIds.CamBlinded, b.transform.position); blind.OnRecovered += () => Play(SoundIds.CamRecovered, b.transform.position);
            }
            foreach (var floor in FindObjectsByType<CrunchyFloor>(FindObjectsSortMode.None)) if (Hook(floor))
            {
                var noise = floor.GetComponentInChildren<Senses2026.Noise>(true); string id = FloorKind(floor.name); // The noise lives on a child moved to her feet
                if (noise) noise.OnAnyNoiseReleased += (db, pos) => Play(id, pos, Mathf.Clamp01(0.45f + db / 160f));
            }
            foreach (var prop in FindObjectsByType<NoisyProp>(FindObjectsSortMode.None)) if (Hook(prop))
            {
                var p = prop; string id = PropKind(prop.name + " " + (prop.transform.parent ? prop.transform.parent.name : ""));
                prop.OnNoise += meters => { if (Time.timeSinceLevelLoad > 1f) Play(id, p.transform.position, Mathf.Lerp(0.4f, 1f, Mathf.InverseLerp(3f, 10f, meters))); }; // Louder crash = louder sound (not while the stacks settle at the start)
            }
            foreach (var door in FindObjectsByType<SetDoor>(FindObjectsSortMode.None)) if (Hook(door))
            {
                var d = door; door.OnLockedTry += () => Play(SoundIds.DoorLocked, d.transform.position); door.OnExit += () => Play(SoundIds.DoorExit);
            }
            foreach (var projector in FindObjectsByType<BossProjector>(FindObjectsSortMode.None)) if (Hook(projector))
                projector.OnProjected += pr => Play(SoundIds.Projector, pr.transform.position);
            foreach (var timer in FindObjectsByType<SetTimer>(FindObjectsSortMode.None)) if (Hook(timer))
            {
                timer.OnTick += left => { int s = Mathf.CeilToInt(left); if (s <= 10 && s > 0 && s != m_lastTick) { m_lastTick = s; Play(SoundIds.TimerTick, null, 1f, s <= 3 ? 1.25f : 1f); } };
                timer.OnWarning += () => Play(SoundIds.TimerWarning);
                timer.OnTimeUp += () => Play(SoundIds.TimerUp);
            }
            foreach (var gameOver in FindObjectsByType<GameOverSequence>(FindObjectsSortMode.None)) if (Hook(gameOver))
                gameOver.OnGameOverStarted += () => { m_gameOver = true; m_musicTarget = 0f; m_chaseTarget = 0f; Play(SoundIds.GameOver); };
            foreach (var button in FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None)) if (Hook(button))
                button.onClick.AddListener(() => Play(SoundIds.UiClick));
        }

        void HookEnemy(EnemyAI enemy)
        {
            m_enemyStates[enemy] = enemy.State; m_enemyStepTimers[enemy] = Random.Range(0f, 0.5f);
            var e = enemy;
            enemy.OnStateChanged += state =>
            {
                var before = m_enemyStates.TryGetValue(e, out var s) ? s : EnemyState.Patrol; m_enemyStates[e] = state;
                if (Time.timeSinceLevelLoad < 0.5f) return; // Set-up
                Vector3 at = e.transform.position;
                if (state == EnemyState.Chase && before != EnemyState.Chase) Play(SoundIds.EnemyAlert, at); // "!"
                else if (state == EnemyState.Investigate && before == EnemyState.Patrol) Play(SoundIds.EnemySuspicious, at); // "?"
                else if (state == EnemyState.Investigate && before == EnemyState.Chase) Play(SoundIds.EnemyLost, at); // Lost her
                else if (state == EnemyState.Dead) Play(SoundIds.EnemyErased, at); // Erased by ink or corrector
            };
            enemy.OnAttack += _ => Play(SoundIds.EnemyAttack, e.transform.position);
            if (enemy is BossReplacement boss)
            {
                int last = int.MaxValue;
                boss.OnHealthChanged += (current, max) => { if (current < last && last != int.MaxValue) Play(SoundIds.BossHit, boss.transform.position); last = current; };
                boss.OnPhaseChanged += _ => Play(SoundIds.BossPhase);
                boss.OnStunned += _ => Play(SoundIds.BossStunned, boss.transform.position);
                boss.OnDefeated += () => { Play(SoundIds.BossDefeated); m_musicTarget = 0f; };
            }
        }

        // Crunchy floor sound from its name (PF_SueloCruje_Cristales, "Suelo con burbujas"...).
        static string FloorKind(string name)
        {
            string n = name.ToLowerInvariant();
            if (n.Contains("burbuja")) return SoundIds.FloorBubble;
            if (n.Contains("pelicula") || n.Contains("película") || n.Contains("cinta")) return SoundIds.FloorFilm;
            return SoundIds.FloorGlass; // Cristales and anything else
        }

        // Falling / pushed prop sound from its name or its stack's name (PF_Pila_LatasPintura, "Pila de rollos de película 4"...).
        static string PropKind(string name)
        {
            string n = name.ToLowerInvariant();
            if (n.Contains("lata")) return SoundIds.PropCans;
            if (n.Contains("botella")) return SoundIds.PropBottles;
            if (n.Contains("rollo")) return SoundIds.PropReels;
            if (n.Contains("cubo") || n.Contains("basura")) return SoundIds.PropBin;
            return SoundIds.PropBox; // Cardboard boxes and anything else
        }

        // ---------- Static gameplay events ----------

        void HandleCollected(Collectible item, GameObject player)
        {
            Vector3 at = item ? item.transform.position : Vector3.zero;
            if (item is MemoryTape) { Play(SoundIds.PickTape); var door = FindAnyObjectByType<SetDoor>(); if (door) Play(SoundIds.DoorUnlock, door.transform.position, 1f); } // The exit opens
            else if (item is HeartPickup) Play(SoundIds.PickHeart);
            else if (item is WeaponPickup) Play(SoundIds.WeaponFound); // Corrector or pen found (09/12)
            else Play(SoundIds.PickInk); // Inkwell (and any other pickup)
        }

        void HandlePointNoise(Vector3 position, float radius, NoiseSource source)
        {
            if (source == NoiseSource.InkImpact) Play(SoundIds.InkSplat, position);
        }

        int m_meleeMissFrame = -1; // Frame of the last corrector miss (its attack event comes right after)
        void HandleMeleeMiss(Transform target, MeleeMissReason reason) { m_meleeMissFrame = Time.frameCount; Play(SoundIds.CorrectorMiss); }
        void HandleAttack(Weapon weapon)
        {
            if (weapon is InkPen) { Play(SoundIds.PenShot); return; }
            if (m_meleeMissFrame == Time.frameCount && Has(SoundIds.CorrectorMiss)) return; // Missed: the miss sound already played instead of the swing
            Play(SoundIds.CorrectorSwing);
        }
        void HandleAttackFailed(Weapon weapon) { if (weapon is InkPen) Play(SoundIds.PenEmpty); }
        void HandleCameraAlarm(CameraAlarm camera) => Play(SoundIds.CamAlarm, camera.transform.position);
    }
}
