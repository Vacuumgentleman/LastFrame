using System.Collections; // Coroutines
using System.Collections.Generic; // Queue
using Febucci.TextAnimatorForUnity; // AnimatorSettingsScriptable
using Febucci.TextAnimatorForUnity.TextMeshPro; // TextAnimator_TMP
using LastFrame.Collectibles; // MemoryTape
using LastFrame.Core; // GameplayLock
using LastFrame.Level; // SetDoor
using MoreMountains.Feedbacks; // MMF_Player and feedbacks
using MoreMountains.Tools; // MMTweenType
using TMPro; // TextMeshProUGUI
using Unity.Cinemachine; // CinemachineCamera, CinemachineBrain
using UnityEngine; // MonoBehaviour
using UnityEngine.InputSystem; // Skip keys
using UnityEngine.UI; // Canvas, Image

namespace LastFrame.GameFeel // Game feel (Feel) of Last Frame
{
    /// <summary>
    /// Short cinematics of the sets (05/12): the game pauses (time scale 0), black bars slide in, a splash card or a caption
    /// written with Text Animator appears, and a Cinemachine shot blends to something worth seeing (the door, the tape, an enemy).
    /// The brain ignores the time scale, so blends and Feel (unscaled) keep moving while the level is frozen.
    /// Built-in in every set: picking up the tape shows "Recuerdo recuperado" and the door opening; trying the door without
    /// the tape shows where the tape is. The tutorial queues its own sequences with the same building blocks.
    /// E, Space, Enter or a click shortens a hold.
    /// </summary>
    [DefaultExecutionOrder(-40)] // Before gameplay raises events
    public class CinematicDirector : MonoBehaviour // Pause + camera shot + text
    {
        [Header("Text")]
        [SerializeField] TMP_FontAsset m_font; // DynaPuff
        [SerializeField] AnimatorSettingsScriptable m_animatorSettings; // Text Animator settings (unscaled time)
        [SerializeField] string m_continueHint = "Cualquier tecla para continuar"; // Under a dialogue line
        [SerializeField] float m_readMinimum = 0.8f; // Seconds before a key closes a dialogue line

        [Header("Shots")]
        [SerializeField] float m_blend = 0.7f; // Seconds of the camera blend in and out
        [SerializeField] float m_shotDistance = 8f; // Distance of a generic shot to its target
        [SerializeField] float m_shotPitch = 48f; // Degrees down of a generic shot
        [SerializeField] float m_letterbox = 0.11f; // Height of each black bar (screen fraction)

        [Header("Built-in sequences")]
        [SerializeField] bool m_tapeSequence = true; // Splash + door shot when the tape is picked up
        [SerializeField] bool m_lockedDoorSequence = true; // Tape shot when the door is tried without it
        [SerializeField] float m_lockedDoorCooldown = 4f; // Seconds before the locked shot can play again

        static CinematicDirector s_instance; // Scene instance
        readonly Queue<IEnumerator> m_queue = new Queue<IEnumerator>(); // Waiting sequences
        bool m_running; // A sequence is on screen
        float m_savedTimeScale = 1f; // Restored at the end
        float m_lastLockedShot = -99f; // Locked door cooldown

        CinemachineCamera m_shotCam; // Camera of the shots
        CinemachineBrain m_brain; // On the main camera
        RectTransform m_barTop, m_barBottom; // Letterbox
        CanvasGroup m_splashGroup; // Splash card
        TextAnimator_TMP m_splashTitle, m_splashSubtitle; // Splash texts
        [Header("Weapon notification")]
        [SerializeField] Sprite m_correctorIcon;
        [SerializeField] Sprite m_penIcon;
        CanvasGroup m_unlockGroup;
        Image m_unlockIcon;
        TextAnimator_TMP m_unlockTitle, m_unlockSubtitle;
        CanvasGroup m_captionGroup; // Caption box
        TextAnimator_TMP m_caption; // Caption text
        CanvasGroup m_fade; // Black screen between sets
        CanvasGroup m_hintGroup; // "Any key" hint
        MMF_Player m_splashIn, m_captionIn; // Feel entrances

        /// <summary>True while a cinematic owns the screen.</summary>
        public static bool IsPlaying => s_instance && s_instance.m_running; // Shortcut
        /// <summary>The scene's director (null outside the sets).</summary>
        public static CinematicDirector Instance => s_instance; // Shortcut

        void Awake()
        {
            s_instance = this; // Register
            var cam = Camera.main; // Gameplay camera
            m_brain = cam ? cam.GetComponent<CinemachineBrain>() : null; // Cinemachine brain
            if (m_brain) m_brain.IgnoreTimeScale = true; // Blends during the pause
            BuildShotCamera(); // Cinematic camera
            BuildOverlay(); // Bars, splash, caption
        }

        void OnEnable()
        {
            MemoryTape.OnTapeCollected += HandleTape; // Tape -> door shot
        }

        void OnDisable()
        {
            MemoryTape.OnTapeCollected -= HandleTape;
            foreach (var door in FindObjectsByType<SetDoor>(FindObjectsInactive.Include)) door.OnLockedTry -= HandleLockedDoor;
        }

        void Start()
        {
            foreach (var door in FindObjectsByType<SetDoor>(FindObjectsInactive.Include)) { door.OnLockedTry += HandleLockedDoor; var d = door; door.OnExit += () => HandleExit(d); } // Locked tries and exit transition
            StartCoroutine(FadeIn()); // From black
        }

        void OnDestroy()
        {
            if (s_instance == this) s_instance = null; // Unregister
            if (m_running) { Time.timeScale = m_savedTimeScale; GameplayLock.IsLocked = false; RestoreHud(); } // Never leave the game frozen or the HUD hidden
        }

        // ---------- Public API ----------

        /// <summary>Queues a sequence. It runs after the current one, inside Begin/End (paused, bars on).</summary>
        public static void Play(IEnumerator sequence)
        {
            if (!s_instance || sequence == null) return; // No director in this scene
            s_instance.m_queue.Enqueue(sequence); // Wait for its turn
            if (!s_instance.m_running) s_instance.StartCoroutine(s_instance.RunQueue()); // Start now
        }

        /// <summary>Splash card in the middle of the screen (title + subtitle) for some real seconds.</summary>
        public IEnumerator Splash(string title, string subtitle, float hold)
        {
            m_splashTitle.SetText(title); // Big words
            m_splashSubtitle.SetText(subtitle ?? ""); // Small words
            m_splashGroup.gameObject.SetActive(true); // Show
            m_splashIn.PlayFeedbacks(); // Pop in (Feel)
            yield return Hold(hold); // Read it
            yield return Fade(m_splashGroup, 1f, 0f, 0.25f); // Fade out
            m_splashGroup.gameObject.SetActive(false); // Hide
        }

        // Presentation only: the tutorial still owns the unlock sequence and its timing.
        public IEnumerator WeaponSplash(bool corrector, string title, string subtitle, float hold)
        {
            m_unlockIcon.sprite = corrector ? m_correctorIcon : m_penIcon;
            m_unlockIcon.enabled = m_unlockIcon.sprite != null;
            m_unlockTitle.SetText(title);
            m_unlockSubtitle.SetText(subtitle ?? "");
            m_unlockGroup.gameObject.SetActive(true);
            m_unlockGroup.alpha = 1f;
            float start = Time.unscaledTime;
            while (Time.unscaledTime - start < hold)
            {
                float elapsed = Time.unscaledTime - start;
                m_unlockGroup.alpha = Mathf.Clamp01(elapsed / 0.18f);
                if (elapsed > 0.45f && SkipPressed()) break;
                yield return null;
            }
            yield return Fade(m_unlockGroup, m_unlockGroup.alpha, 0f, 0.25f);
            m_unlockGroup.gameObject.SetActive(false);
        }

        void BuildWeaponNotification(RectTransform parent)
        {
            var panel = Panel(parent, "Weapon Unlock", new Vector2(1f, m_letterbox), new Vector2(1f, m_letterbox), new Color(0.07f, 0.05f, 0.1f, 0.95f));
            panel.pivot = new Vector2(1f, 0f);
            panel.sizeDelta = new Vector2(690f, 190f);
            panel.anchoredPosition = new Vector2(-36f, 24f);
            var bg = panel.GetComponent<Image>();
            var sprite = Resources.Load<Sprite>("Notifications/UI_UnlockPanel");
            if (sprite) { bg.sprite = sprite; bg.color = Color.white; bg.type = sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple; bg.pixelsPerUnitMultiplier = 3f; }
            m_unlockGroup = panel.gameObject.AddComponent<CanvasGroup>();
            m_unlockGroup.blocksRaycasts = false;
            var icon = Panel(panel, "Weapon Icon", new Vector2(0.04f, 0.15f), new Vector2(0.23f, 0.85f), Color.white);
            m_unlockIcon = icon.GetComponent<Image>();
            m_unlockIcon.preserveAspect = true;
            var divider = Panel(panel, "Divider", new Vector2(0.25f, 0.19f), new Vector2(0.254f, 0.81f), new Color32(226, 189, 115, 255));
            m_unlockTitle = Label(panel, "Title", 38, new Vector2(0.28f, 0.49f), new Vector2(0.95f, 0.88f), new Color32(226, 189, 115, 255));
            m_unlockSubtitle = Label(panel, "Subtitle", 30, new Vector2(0.28f, 0.12f), new Vector2(0.95f, 0.49f), new Color32(241, 223, 192, 255));
            var title = m_unlockTitle.GetComponent<TMP_Text>();
            title.enableAutoSizing = true; title.fontSizeMin = 26f; title.fontSizeMax = 38f;
            var subtitle = m_unlockSubtitle.GetComponent<TMP_Text>();
            subtitle.enableAutoSizing = true; subtitle.fontSizeMin = 22f; subtitle.fontSizeMax = 30f;
            panel.gameObject.SetActive(false);
        }

        /// <summary>Memory picture of a tape (05/12): the film frame fills the middle of the screen, title above, tape number below.</summary>
        public IEnumerator MemoryPicture(Texture2D picture, string title, string subtitle, float hold)
        {
            if (!m_memoryGroup) BuildMemoryPanel();
            m_memoryImage.texture = picture;
            m_memoryFitter.aspectRatio = picture.height > 0 ? (float)picture.width / picture.height : 1.5f;
            m_memoryTitle.SetText(title); m_memorySubtitle.SetText(subtitle ?? "");
            m_memoryGroup.gameObject.SetActive(true);
            yield return Fade(m_memoryGroup, 0f, 1f, 0.25f);
            UIJuice.Pop(m_memoryImage.transform, 1.06f, 0.45f); // Frame stamps in (Feel)
            yield return Hold(hold);
            yield return Fade(m_memoryGroup, 1f, 0f, 0.3f);
            m_memoryGroup.gameObject.SetActive(false);
        }

        // Tape number = set number in the scene name ("10_Set1_Tutorial" -> 1). 0 if the scene is not a set.
        // Caption under each memory picture, by set (05/12: asked by the team instead of Vaquera, Detective, Exploradora, Pirata).
        static readonly string[] k_tapeMemories = { "Recuerdos de producción", "Recuerdo de una investigación", "Recuerdos de una aventura en peligro", "Escape" };
        const string k_lastTapeMemory = "Te sientes completa"; // Tape 5 (El Reemplazo drops it)

        static int TapeNumber()
        {
            var m = System.Text.RegularExpressions.Regex.Match(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name, @"Set(\d+)");
            return m.Success ? int.Parse(m.Groups[1].Value) : 0;
        }

        CanvasGroup m_memoryGroup; RawImage m_memoryImage; AspectRatioFitter m_memoryFitter; TextAnimator_TMP m_memoryTitle, m_memorySubtitle; // Memory picture

        void BuildMemoryPanel()
        {
            var canvas = GetComponentInChildren<Canvas>(true).transform;
            var back = Panel((RectTransform)canvas, "Memory Picture", Vector2.zero, Vector2.one, new Color(0.04f, 0.03f, 0.06f, 0.93f));
            back.SetSiblingIndex(Mathf.Max(0, canvas.childCount - 2)); // Under the black fade
            m_memoryGroup = back.gameObject.AddComponent<CanvasGroup>(); m_memoryGroup.blocksRaycasts = false;
            var frameGo = new GameObject("Picture", typeof(RectTransform)); frameGo.transform.SetParent(back, false);
            var frt = (RectTransform)frameGo.transform; frt.anchorMin = new Vector2(0.14f, 0.17f); frt.anchorMax = new Vector2(0.86f, 0.83f); frt.offsetMin = frt.offsetMax = Vector2.zero;
            var holder = new GameObject("Image", typeof(RectTransform)); holder.transform.SetParent(frt, false);
            var hrt = (RectTransform)holder.transform; hrt.anchorMin = Vector2.zero; hrt.anchorMax = Vector2.one; hrt.offsetMin = hrt.offsetMax = Vector2.zero;
            m_memoryImage = holder.AddComponent<RawImage>(); m_memoryImage.raycastTarget = false;
            m_memoryFitter = holder.AddComponent<AspectRatioFitter>(); m_memoryFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            m_memoryTitle = Label(back, "Title", 76, new Vector2(0f, 0.84f), new Vector2(1f, 0.98f), new Color(1f, 0.86f, 0.35f));
            m_memorySubtitle = Label(back, "Subtitle", 44, new Vector2(0f, 0.04f), new Vector2(1f, 0.16f), new Color(0.97f, 0.93f, 0.85f));
            back.gameObject.SetActive(false);
        }

        /// <summary>Blends the camera to look at a point from a position, with an optional caption, then holds.</summary>
        public IEnumerator Shot(Vector3 cameraPosition, Vector3 lookAt, string caption, float hold)
        {
            if (m_shotCam)
            {
                m_shotCam.transform.SetPositionAndRotation(cameraPosition, Quaternion.LookRotation(lookAt - cameraPosition)); // Frame
                m_shotCam.Lens.FieldOfView = GameplayFov(); // Same lens as gameplay
                m_shotCam.gameObject.SetActive(true); // Brain blends to it
                yield return Wait(m_blend); // Blend in
            }
            if (!string.IsNullOrEmpty(caption)) ShowCaption(caption); // Explain
            yield return Hold(hold); // Look
            HideCaption(); // Done
        }

        /// <summary>Generic shot of a target, from the gameplay angle but closer.</summary>
        public IEnumerator ShotOf(Vector3 target, string caption, float hold, float distanceScale = 1f, float pitch = -1f, float lookHeight = 0.8f)
        {
            Vector3 dir = Quaternion.Euler(pitch > 0f ? pitch : m_shotPitch, GameplayYaw(), 0f) * Vector3.forward; // Same heading as gameplay
            Vector3 look = target + Vector3.up * lookHeight; // What to frame
            yield return Shot(look - dir * m_shotDistance * distanceScale, look, caption, hold); // Frame it
        }

        /// <summary>05/12: fades the whole screen to black (before loading the ending from a sequence).</summary>
        public IEnumerator FadeToBlack(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) { m_fade.alpha = Mathf.Clamp01(t / seconds); yield return null; }
            m_fade.alpha = 1f;
        }

        /// <summary>Back to the gameplay camera (the blend runs while still paused).</summary>
        public IEnumerator ReturnToPlayer()
        {
            if (!m_shotCam || !m_shotCam.gameObject.activeSelf) yield break; // Already there
            m_shotCam.gameObject.SetActive(false); // Brain blends back
            yield return Wait(m_blend); // Blend out
        }

        /// <summary>Shows a caption at the bottom (Text Animator tags allowed).</summary>
        public void ShowCaption(string text)
        {
            m_captionGroup.gameObject.SetActive(true); // Show the box
            m_caption.SetText(text); // Letters with their effects
            m_captionIn.PlayFeedbacks(); // Slide up (Feel)
        }

        /// <summary>Hides the caption.</summary>
        public void HideCaption() => m_captionGroup.gameObject.SetActive(false); // Gone

        /// <summary>Waits real seconds, shortened by E / Space / Enter / click after a short minimum.</summary>
        public IEnumerator Hold(float seconds)
        {
            float start = Time.unscaledTime; // Start
            while (Time.unscaledTime - start < seconds)
            {
                if (Time.unscaledTime - start > 0.45f && SkipPressed()) break; // Impatient player
                yield return null;
            }
        }

        /// <summary>Dialogue line: stays until the player presses any key (or clicks), with a hint that says so.</summary>
        public IEnumerator Read(string text)
        {
            ShowCaption(text); // Line
            float start = Time.unscaledTime; // Start
            while (Time.unscaledTime - start < m_readMinimum || !AnyKeyPressed()) // The minimum: keys still pressed from the gameplay must not skip it
            {
                float t = Time.unscaledTime - start - m_readMinimum; // The hint appears when the key works
                m_hintGroup.alpha = t < 0f ? 0f : 0.65f + 0.35f * Mathf.Sin(t * 4f); // Breathing
                yield return null;
            }
            m_hintGroup.alpha = 0f; // Gone
            HideCaption(); // Read
        }

        // ---------- Built-in sequences ----------

        // Tape: splash, then the door opening.
        void HandleTape(MemoryTape tape)
        {
            if (!m_tapeSequence) return; // Turned off
            Play(TapeSequence(tape.MemoryName)); // Queue it
        }

        IEnumerator TapeSequence(string memory)
        {
            int number = TapeNumber(); // 05/12: each tape shows its memory picture
            if (number >= 1 && number <= k_tapeMemories.Length) memory = k_tapeMemories[number - 1]; // 05/12, fifth pass: what each tape holds (the old character names stay in the scenes)
            else if (number == k_tapeMemories.Length + 1) memory = k_lastTapeMemory; // 05/12: the boss tape said "Vaquera" (old name in its prefab)
            string subtitle = string.IsNullOrEmpty(memory) ? "La salida se abrió" : "<i>" + memory + "</i>"; // Name of the memory
            // 05/12: the picture files were numbered backwards (Cinta_4 = bocetos de producción ... Cinta_1 = escape en helicóptero), so tape N shows Cinta_(5-N). The files stay as they are.
            int pictureNumber = number >= 1 && number <= k_tapeMemories.Length ? k_tapeMemories.Length + 1 - number : number;
            var picture = number > 0 ? Resources.Load<Texture2D>("Cintas/Cinta_" + pictureNumber) : null;
            if (picture) yield return MemoryPicture(picture, "<bounce>¡Recuerdo recuperado!</bounce>", "Cinta " + number + (string.IsNullOrEmpty(memory) ? "" : " · " + subtitle), 3.4f);
            else yield return Splash("<bounce>¡Recuerdo recuperado!</bounce>", subtitle, 1.8f); // Card
            var door = FindAnyObjectByType<SetDoor>(); // Exit of the set
            if (door && door.IsOpen) yield return ShotOf(door.transform.position, "<wave>La salida está abierta</wave>", 2f, 1f, 26f, 1.8f); // Door opens, seen from the front (its visual animates in unscaled time)
            else if (door) { ShowCaption(door.LockReason + "\n<size=75%>La puerta sigue cerrada</size>"); yield return Hold(2.2f); HideCaption(); } // Tutorial: still missing something
            yield return ReturnToPlayer(); // Back to Ollie
        }

        // Door still locked: freeze a moment and show what is missing.
        void HandleLockedDoor()
        {
            if (!m_lockedDoorSequence || Time.unscaledTime - m_lastLockedShot < m_lockedDoorCooldown) return; // Turned off or too soon
            m_lastLockedShot = Time.unscaledTime; // Remember
            Play(LockedDoorSequence()); // Queue it
        }

        IEnumerator LockedDoorSequence()
        {
            yield return Wait(0.3f); // Freeze beat on the locked door
            var door = FindAnyObjectByType<SetDoor>();
            string reason = door ? door.LockReason : "<shake>Necesitas la cinta</shake>"; // What is missing
            Transform where = null; // Where to look
            if (!MemoryTape.HasTapeOfThisSet) { var tape = FindAnyObjectByType<MemoryTape>(); if (tape && !tape.IsCollected) where = tape.transform; }
            else foreach (var w in FindObjectsByType<WeaponPickup>()) if (!w.IsCollected) { where = w.transform; break; } // Missing weapon (tutorial)
            if (!where && MemoryTape.HasTapeOfThisSet) foreach (var s in FindObjectsByType<InkTarget>()) if (!s.IsHit) { where = s.transform; break; } // ON AIR sign not hit yet (05/12)
            if (where) yield return ShotOf(where.position, reason + "\n<size=75%>Está por aquí</size>", 2.2f, 0.8f, 38f, 0.6f); // Show it
            else { ShowCaption(reason + "\n<size=75%>Búscalo en el set</size>"); yield return Hold(1.8f); HideCaption(); } // Not placed yet (boss)
            yield return ReturnToPlayer(); // Back to Ollie
        }

        // Ollie crosses the door: she walks through while the screen fades to black (the next set fades in).
        void HandleExit(SetDoor door) => StartCoroutine(ExitTransition(door));

        IEnumerator ExitTransition(SetDoor door)
        {
            GameplayLock.IsLocked = true; // No input while leaving
            var player = FindAnyObjectByType<LastFrame.Player.PlayerHealth>();
            var cc = player ? player.GetComponent<CharacterController>() : null;
            Vector3 dir = door.transform.position - (player ? player.transform.position : door.transform.position); dir.y = 0f;
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : door.transform.forward; // Through the doorway
            ShowCaption("<wave>Siguiente set...</wave>");
            for (float t = 0f; t < 0.55f; t += Time.unscaledDeltaTime)
            {
                if (cc && cc.enabled) cc.Move(dir * 3f * Time.unscaledDeltaTime); // Walk in
                m_fade.alpha = t / 0.55f; // To black
                yield return null;
            }
            m_fade.alpha = 1f; // Hold black until the load (SetDoor loads the scene)
        }

        // Fades in from black when the set starts (matches the exit fade of the previous set).
        IEnumerator FadeIn()
        {
            m_fade.alpha = 1f;
            yield return null; // First frame drawn black
            for (float t = 0f; t < 0.7f; t += Time.unscaledDeltaTime) { m_fade.alpha = 1f - t / 0.7f; yield return null; }
            m_fade.alpha = 0f;
        }

        // ---------- Runner ----------

        IEnumerator RunQueue()
        {
            m_running = true; // Busy
            Begin(); // Pause and bars
            yield return Bars(0f, m_letterbox, 0.3f); // Bars in
            while (m_queue.Count > 0) yield return m_queue.Dequeue(); // Every waiting sequence
            yield return ReturnToPlayer(); // Safety: camera back
            HideCaption();
            yield return Bars(m_letterbox, 0f, 0.25f); // Bars out
            End(); // Resume
            m_running = false; // Free
        }

        void Begin()
        {
            m_savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f; // What to restore
            Time.timeScale = 0f; // Freeze the level
            GameplayLock.IsLocked = true; // No input
            CollectHud(); // Hidden while the bars are in
        }

        void End()
        {
            Time.timeScale = m_savedTimeScale; // Resume
            GameplayLock.IsLocked = false; // Input back
            RestoreHud(); // HUD back
        }

        // ---------- Helpers ----------

        static bool SkipPressed()
        {
            var k = Keyboard.current; var m = Mouse.current; // Devices
            return (k != null && (k.eKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame))
                || (m != null && m.leftButton.wasPressedThisFrame);
        }

        // Any key, click or main gamepad button (not Escape: that one is the pause).
        static bool AnyKeyPressed()
        {
            var k = Keyboard.current; var m = Mouse.current; var g = Gamepad.current; // Devices
            return (k != null && k.anyKey.wasPressedThisFrame && !k.escapeKey.isPressed)
                || (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame))
                || (g != null && (g.buttonSouth.wasPressedThisFrame || g.startButton.wasPressedThisFrame));
        }

        static IEnumerator Wait(float seconds)
        {
            float end = Time.unscaledTime + seconds; // Real time
            while (Time.unscaledTime < end) yield return null;
        }

        static IEnumerator Fade(CanvasGroup group, float from, float to, float duration)
        {
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime) { group.alpha = Mathf.Lerp(from, to, t / duration); yield return null; }
            group.alpha = to; // Exact
        }

        IEnumerator Bars(float from, float to, float duration)
        {
            for (float t = 0f; t <= duration; t += Time.unscaledDeltaTime) { SetBars(Mathf.SmoothStep(from, to, t / duration)); yield return null; }
            SetBars(to); // Exact
        }

        void SetBars(float h)
        {
            m_barTop.anchorMin = new Vector2(0f, 1f - h); // Grows down from the top
            m_barBottom.anchorMax = new Vector2(1f, h); // Grows up from the bottom
            float k = m_letterbox > 0f ? Mathf.Clamp01(h / m_letterbox) : 0f; // 0 = gameplay, 1 = cinematic
            for (int i = 0; i < m_hud.Count; i++) if (m_hud[i].group) m_hud[i].group.alpha = m_hud[i].alpha * (1f - k); // HUD fades with the bars
        }

        // 05/12, fourth pass: in cinematic mode nothing of the HUD may peek past the bars (heart, weapons, tapes).
        // Every other screen canvas fades out with the bars and comes back when they leave.
        struct HiddenCanvas { public CanvasGroup group; public float alpha; }
        readonly List<HiddenCanvas> m_hud = new List<HiddenCanvas>();

        void CollectHud()
        {
            m_hud.Clear();
            foreach (var c in FindObjectsByType<Canvas>())
            {
                if (!c.isRootCanvas || c.renderMode == RenderMode.WorldSpace || !c.isActiveAndEnabled) continue;
                if (c.transform.IsChildOf(transform)) continue; // Our own bars and texts
                var g = c.GetComponent<CanvasGroup>(); if (!g) g = c.gameObject.AddComponent<CanvasGroup>();
                m_hud.Add(new HiddenCanvas { group = g, alpha = g.alpha });
            }
        }

        void RestoreHud()
        {
            foreach (var h in m_hud) if (h.group) h.group.alpha = h.alpha;
            m_hud.Clear();
        }

        float GameplayFov()
        {
            var cam = Camera.main; // Output camera
            return cam ? cam.fieldOfView : 40f; // Current lens
        }

        float GameplayYaw()
        {
            var cam = Camera.main; // Output camera
            return cam ? cam.transform.eulerAngles.y : 0f; // Same heading as gameplay
        }

        // ---------- Building ----------

        void BuildShotCamera()
        {
            var go = new GameObject("CM Cinematic Shot"); // Cinematic camera
            go.transform.SetParent(transform, false);
            m_shotCam = go.AddComponent<CinemachineCamera>(); // Positioned by code, no body or aim
            m_shotCam.Priority = 50; // Above the gameplay camera while active
            go.SetActive(false); // Off until a shot
            if (m_brain) m_brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, m_blend); // Smooth blends
        }

        void BuildOverlay()
        {
            var canvasGo = new GameObject("Cinematic Overlay", typeof(RectTransform)); // Screen overlay
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 400; // Above the HUD
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            m_barTop = Bar(canvasGo.transform, "Bar Top", new Vector2(0, 1), new Vector2(1, 1)); // Letterbox top
            m_barBottom = Bar(canvasGo.transform, "Bar Bottom", new Vector2(0, 0), new Vector2(1, 0)); // Letterbox bottom

            // Splash card: dark paper band across the middle with a big title and a subtitle.
            var splash = Panel(canvasGo.transform, "Splash", new Vector2(0, 0.36f), new Vector2(1, 0.64f), new Color(0.07f, 0.05f, 0.1f, 0.88f));
            m_splashGroup = splash.gameObject.AddComponent<CanvasGroup>();
            m_splashGroup.blocksRaycasts = false;
            m_splashTitle = Label(splash, "Title", 96, new Vector2(0, 0.38f), new Vector2(1, 1f), new Color(1f, 0.86f, 0.35f));
            m_splashSubtitle = Label(splash, "Subtitle", 44, new Vector2(0, 0f), new Vector2(1, 0.4f), new Color(0.93f, 0.9f, 0.85f));
            m_splashIn = NewPlayer(splash.gameObject);
            var fade = (MMF_CanvasGroup)m_splashIn.AddFeedback(typeof(MMF_CanvasGroup)); // Fade in
            fade.TargetCanvasGroup = m_splashGroup;
            fade.Mode = MMF_CanvasGroup.Modes.Instant; fade.InstantAlpha = 1f;
            var pop = (MMF_Scale)m_splashIn.AddFeedback(typeof(MMF_Scale)); // Stamp pop
            pop.AnimateScaleTarget = splash;
            pop.Mode = MMF_Scale.Modes.Absolute; pop.UniformScaling = true;
            pop.AnimateScaleDuration = 0.35f; pop.RemapCurveZero = 0f; pop.RemapCurveOne = 1f;
            pop.AnimateScaleTweenX = new MMTweenType(new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(0.55f, 1.08f), new Keyframe(1, 1)));
            pop.Timing.TimescaleMode = TimescaleModes.Unscaled;
            var shake = (MMF_CameraShake)m_splashIn.AddFeedback(typeof(MMF_CameraShake)); // Small thump
            shake.CameraShakeProperties = new MMCameraShakeProperties(0.15f, 0.8f, 30f);
            shake.Timing.TimescaleMode = TimescaleModes.Unscaled;
            m_splashIn.Initialization();
            splash.gameObject.SetActive(false);

            // Caption box above the bottom bar.
            var caption = Panel(canvasGo.transform, "Caption", new Vector2(0.21f, 0.13f), new Vector2(0.79f, 0.30f), new Color(0.07f, 0.05f, 0.1f, 0.82f));
            var captionBg = caption.GetComponent<Image>();
            var captionSprite = Resources.Load<Sprite>("Notifications/UI_HintPanel");
            if (captionSprite)
            {
                captionBg.sprite = captionSprite;
                captionBg.color = Color.white;
                captionBg.type = captionSprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
                captionBg.pixelsPerUnitMultiplier = 3f;
            }
            m_captionGroup = caption.gameObject.AddComponent<CanvasGroup>();
            m_captionGroup.blocksRaycasts = false;
            m_caption = Label(caption, "Text", 46, new Vector2(0.06f, 0.14f), new Vector2(0.94f, 0.86f), new Color32(241, 223, 192, 255));
            var words = m_caption.GetComponent<TMP_Text>(); words.wordSpacing = 18f; words.characterSpacing = 1f; // The letters of this font are wide: the words ran together
            words.enableAutoSizing = true; words.fontSizeMin = 30f; words.fontSizeMax = 46f; // Long lines never leave the box
            var hint = Panel(canvasGo.transform, "Continue Hint", new Vector2(0.2f, 0.015f), new Vector2(0.8f, 0.1f), Color.clear); // In the bottom black bar
            m_hintGroup = hint.gameObject.AddComponent<CanvasGroup>(); m_hintGroup.blocksRaycasts = false; m_hintGroup.alpha = 0f; // Only in dialogues
            Label(hint, "Text", 34, Vector2.zero, Vector2.one, new Color(1f, 0.86f, 0.35f)).SetText(m_continueHint); // Yellow
            m_captionIn = NewPlayer(caption.gameObject);
            var slide = (MMF_Position)m_captionIn.AddFeedback(typeof(MMF_Position)); // Slide up
            slide.AnimatePositionTarget = caption.gameObject;
            slide.Space = MMF_Position.Spaces.RectTransform;
            slide.Mode = MMF_Position.Modes.AtoB;
            slide.RelativePosition = true;
            slide.InitialPosition = new Vector3(0, -40f, 0); slide.DestinationPosition = Vector3.zero;
            slide.AnimatePositionDuration = 0.3f;
            slide.AnimatePositionTween = new MMTweenType(MMTween.MMTweenCurve.EaseOutOverhead);
            slide.Timing.TimescaleMode = TimescaleModes.Unscaled;
            m_captionIn.Initialization();
            caption.gameObject.SetActive(false);

            BuildWeaponNotification((RectTransform)canvasGo.transform);

            // Black screen for set transitions (on top of everything).
            var fadePanel = Panel(canvasGo.transform, "Fade", Vector2.zero, Vector2.one, Color.black);
            m_fade = fadePanel.gameObject.AddComponent<CanvasGroup>(); m_fade.blocksRaycasts = false; m_fade.alpha = 1f;
        }

        static MMF_Player NewPlayer(GameObject go)
        {
            var p = go.AddComponent<MMF_Player>();
            p.InitializationMode = MMFeedbacks.InitializationModes.Script;
            p.CanPlayWhileAlreadyPlaying = true;
            return p;
        }

        static RectTransform Bar(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var rt = Panel(parent, name, min, max, Color.black); // Black bar
            return rt;
        }

        static RectTransform Panel(Transform parent, string name, Vector2 min, Vector2 max, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = rt.offsetMax = Vector2.zero; // Stretch
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.color = color; img.raycastTarget = false;
            return rt;
        }

        TextAnimator_TMP Label(RectTransform parent, string name, float size, Vector2 min, Vector2 max, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (m_font) tmp.font = m_font;
            tmp.fontSize = size; tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            LastFrame.GameFeel.UIJuice.Outline(tmp, 0.18f, new Color32(20, 14, 28, 255));
            var anim = go.AddComponent<TextAnimator_TMP>();
            if (m_animatorSettings) anim.sharedSettings = m_animatorSettings; // Unscaled time
            return anim;
        }
    }
}
