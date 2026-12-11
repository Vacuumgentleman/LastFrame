using System.Collections; // Coroutines
using System.Collections.Generic; // Lists
using LastFrame.Audio; // GameAudio, SoundIds
using LastFrame.Collectibles; // InkPickup
using LastFrame.Core; // DamageInfo, IDamageable, GameplayLock
using LastFrame.GameFeel; // CinematicDirector, FeelPopups, ScreenToast, KeyIcons
using LastFrame.Level; // BossGate, BossProjector
using LastFrame.Player; // PlayerMovement, PlayerHealth, InkAmmo
using Senses2026; // Senses
using UnityEngine; // MonoBehaviour
using UnityEngine.AI; // NavMesh

namespace LastFrame.Enemies // Enemy scripts of Last Frame
{
    /// <summary>
    /// 08/12 prototype of the boss fight, "Mancha la copia": it was made with AI out of Ollie's memories (a perfect copy) and Ollie stains it.
    /// Its three lives are the three memories it took: each one it loses flies back to its projector.
    /// One rule: the ink blinds it, and while it is blind (or dizzy, or hit from behind without being seen) any hit takes a life.
    /// If it is looking at her it blocks the ink, so she throws it from hiding or after it misses an attack.
    ///  · Act 1, it hunts her: lights out, it behaves like a guard (sees, hears, searches). Hide and stain it. It undoes the first hit (Ctrl+Z) and comes back harder.
    ///  · Act 2, it copies itself: five identical ones. The ink bursts the false ones and stains the real one.
    ///  · Act 3, it breaks: lights on, it charges. Dodge so it crashes.
    ///  · End: on its knees, empty. Ollie shows it her last frame, the only one it could not copy, and it comes undone.
    /// BossReplacement adds this component and asks it what to do.
    /// In the editor, F8 goes straight to the boss.
    /// </summary>
    public class BossInkFight : MonoBehaviour // New boss fight
    {
        public const int Lives = 3; // Same as Ollie's hearts

        enum Act { Waiting, Hunt, Copies, Broken, Kneeling, Over } // Parts of the fight

        const float k_blindTime = 3f; // Seconds blind after a stain
        const float k_blockAngle = 75f; // Half angle in front of it where it blocks the ink
        const float k_popupHeight = 4.6f; // Words over its head
        const int k_copies = 4; // False ones in act 2 (five in total)
        const int k_undos = 1; // Hits it undoes in act 1
        const float k_inkRespawn = 20f; // Seconds before an arena ink pot comes back (10/12: raised from 15 s to 20 s)
        const string k_arenaInkPrefab = "Level/PF_TinterosArenaSet5"; // Resources: editable arena ink pot layout
        const float k_glitchEvery = 6f; // Act 1, after the undo: seconds between jumps
        const float k_dark = 0.03f; static readonly Color k_darkAmbient = new Color(0.13f, 0.13f, 0.2f); // Lights out
        static readonly Color k_bossColor = new Color(0.45f, 0.9f, 1f), k_ollieColor = new Color(1f, 0.72f, 0.38f), k_inkColor = new Color(0.55f, 0.75f, 1f); // Names and hints

        Act m_act = Act.Waiting; // Where we are
        bool m_frozen; // Between acts: nobody moves
        BossReplacement m_boss; BossMoveset m_moveset; BossRigAnimator m_rig; // Boss parts
        VisionConeDisplay m_cone; GameObject m_label; Transform m_visual; // Its light on the floor, its "!" and its drawing
        PlayerMovement m_ollie; PlayerHealth m_ollieHealth; // Ollie
        Vector3 m_center; float m_gateZ; // Arena
        BossProjector[] m_projectors = new BossProjector[0]; // In order
        readonly List<BossCopy> m_copies = new List<BossCopy>(); // False ones alive
        readonly List<GameObject> m_stains = new List<GameObject>(); // Ink on it
        Transform m_searchPoint; float m_nextSearch; // Act 1: where it looks
        BossDarkness m_darkness; // Act 1: only Ollie and the boss can be seen
        float m_quietUntil; // A breath after each cinematic
        Vector3 m_standingAt; float m_standingSince; // Act 1: it sees her but cannot get closer
        int m_undos; float m_nextGlitch; // Act 1: hits undone so far and next jump
        float m_nextTurn; // Act 2: next one to attack
        float m_nextCharge; // Act 3
        float m_stainedAt = -9f; // Last stain (the same drop does not hurt it too)
        bool m_wasBlind; int m_blockTips; float m_nextCall; // Small memories

        /// <summary>Name of the act for the boss bar.</summary>
        public string ActName => m_act == Act.Hunt ? "Te busca" : m_act == Act.Copies ? "Se copia" : m_act == Act.Broken ? "Se rompe" : "El Reemplazo";
        /// <summary>Nobody attacks now (cinematics, between acts).</summary>
        public bool Frozen => m_frozen || Time.time < m_quietUntil || m_act != Act.Copies || CinematicDirector.IsPlaying || (m_ollieHealth && m_ollieHealth.IsDead);
        /// <summary>It is hiding among its copies.</summary>
        public bool IsAmongCopies => m_act == Act.Copies;
        public float CopySpeed => 3.1f; // Act 2: a bit faster than walking
        public Transform Ollie => m_ollie.transform; // Target

        // ---------- Set up ----------

        void Start()
        {
            m_boss = GetComponent<BossReplacement>(); m_moveset = GetComponent<BossMoveset>(); m_rig = GetComponentInChildren<BossRigAnimator>(true); // Boss
            m_ollie = FindAnyObjectByType<PlayerMovement>(); if (m_ollie) m_ollieHealth = m_ollie.GetComponent<PlayerHealth>(); // Ollie
            m_center = transform.position; // Middle of the arena
            var gate = FindAnyObjectByType<BossGate>(); m_gateZ = gate ? gate.transform.position.z : m_center.z - 9f; // Entrance
            m_cone = GetComponent<VisionConeDisplay>(); // Light on the floor
            m_visual = transform.Find("Visual2D"); // Drawing
            var label = m_visual ? m_visual.Find("Label") : null; if (label) m_label = label.gameObject; // "!"
            if (m_moveset) m_moveset.Tune(30f, 3f, 1f, "¡Chocó! <bounce>¡Pégale ahora!</bounce>", 0.75f); // Numbers of this fight
            CleanArena(); // Nothing that confuses
        }

        // True where the boss fits: next to the back wall its head goes through it.
        bool Fits(Vector3 p) => InArena(p) && p.z < m_gateZ + 13.8f;

        // True for a point inside the arena.
        bool InArena(Vector3 p) => p.z > m_gateZ + 0.3f && p.z < m_gateZ + 18.3f && Mathf.Abs(p.x - m_center.x) < 14.6f;

        // The cameras make no sense here (no guards left to call). Ink pots that come back do.
        void CleanArena()
        {
            foreach (var alarm in FindObjectsByType<CameraAlarm>())
            {
                if (!InArena(alarm.transform.position)) continue; // Outside
                Transform root = alarm.transform; // Up to the whole camera, without taking others with it
                while (root.parent && !root.parent.name.StartsWith("---") && root.parent.GetComponentsInChildren<CameraAlarm>(true).Length <= 1) root = root.parent;
                root.gameObject.SetActive(false); // No one left to call
            }
            m_projectors = FindObjectsByType<BossProjector>(); // All of them
            System.Array.Sort(m_projectors, (a, b) => string.CompareOrdinal(a.name, b.name)); // Proyector 1, 2, 3, 4
            for (int i = 0; i < Lives && i < m_projectors.Length - 1; i++) m_projectors[i].ShowMemory(true); // Her memories are on screen until it takes them
            SpawnArenaInkPots(); // Respawning ink pots inside the arena
        }

        // Uses manual ink pots inside the arena, or spawns the editable layout prefab (falling back to 3 fixed corners).
        void SpawnArenaInkPots()
        {
            bool hasManualPots = false; // Any InkPickup placed inside the arena in Edit Mode
            foreach (var existing in FindObjectsByType<InkPickup>(FindObjectsInactive.Include)) // Check existing scene pots
            {
                if (!InArena(existing.transform.position)) continue; // Outside the boss arena
                existing.RespawnAfter = k_inkRespawn; // Arena pots come back
                hasManualPots = true; // Respect manual placement
            }
            if (hasManualPots) return; // Already placed in the scene

            var layout = Resources.Load<GameObject>(k_arenaInkPrefab); // PF_TinterosArenaSet5
            if (layout) // Editable prefab layout exists
            {
                var group = Instantiate(layout, Vector3.zero, Quaternion.identity); // World-aligned root
                group.name = "Tinteros de la arena (PF_TinterosArenaSet5)"; // Readable root
                foreach (var p in group.GetComponentsInChildren<InkPickup>(true)) { p.RespawnAfter = k_inkRespawn; p.gameObject.SetActive(true); } // Respawn timer on each pot
                return; // Done
            }

            var pot = FindAnyObjectByType<InkPickup>(FindObjectsInactive.Include); // Fallback: any ink pot of the set
            if (!pot) return; // None to copy
            foreach (var at in new[] { new Vector3(0f, 0f, 69f), new Vector3(-12f, 0f, 60f), new Vector3(11.5f, 0f, 60f) }) // Three corners
            {
                if (!NavMesh.SamplePosition(at, out var hit, 2f, NavMesh.AllAreas)) continue; // No floor
                var copy = Instantiate(pot, hit.position, pot.transform.rotation); // Ink pot
                copy.name = "Tintero de la arena"; copy.RespawnAfter = k_inkRespawn; copy.gameObject.SetActive(true); // Comes back
            }
        }

        // ---------- Start of the fight (BossEntrance) ----------

        /// <summary>Entrance, before it appears: Ollie finds her memories on the screens and they are taken to the middle of the arena.</summary>
        public IEnumerator Theft()
        {
            var director = CinematicDirector.Instance; // Camera
            FindLights(); // What to dim
            StartCoroutine(Lights(0.25f, new Color(0.1f, 0.1f, 0.17f), 0.6f)); // Like in a cinema
            yield return director.ShotOf(m_center - Vector3.forward * 2.6f, null, 0.01f, 2.9f, 56f, 0f); // The whole arena, screens over the caption
            yield return director.Read(OllieSays("Un momento... ¿esos son mis recuerdos?"));
            if (GameAudio.Instance) GameAudio.Instance.Play(SoundIds.DoorLocked, null, 1f, 0.7f); // Clack
            for (int i = 0; i < Lives && i < m_projectors.Length - 1; i++) // They leave the screens
            {
                var projector = m_projectors[i];
                projector.ShowMemory(false); // Empty screen
                StartCoroutine(Fly(projector, projector.Picture ? projector.Picture.transform.position : projector.ScreenPoint, m_center + Vector3.up * 2.4f, 1f, 0.15f, 1.6f + i * 0.15f)); // To the middle
            }
            yield return director.Hold(1.1f); // See them go
            StartCoroutine(Lights(1f, m_ambient, 0.4f)); // Back (the entrance flickers them)
            yield return director.Hold(0.45f);
        }

        /// <summary>Entrance, once it appeared: who it is, why it matters, and the lights go out.</summary>
        public IEnumerator Dialogue()
        {
            var director = CinematicDirector.Instance; // Camera already on it
            yield return director.Read(BossSays("Vaya, vaya... la caricatura que se niega a desaparecer."));
            yield return director.Read(BossSays("Me hicieron con IA, a partir de tus dibujos y tus recuerdos. Soy tú, pero perfecta."));
            yield return director.Read(OllieSays("Tienes mis recuerdos, pero no los viviste. ¡Devuélvemelos!"));
            if (GameAudio.Instance) GameAudio.Instance.Play(SoundIds.DoorLocked, null, 1f, 0.6f); // Switch
            GoDark(); // Dark
            yield return director.Read(BossSays("El estudio ya decidió. Se apagan tus reflectores... ¡para siempre!"));
            BossFx.Burst(transform.position + Vector3.up * 1.6f); // Gone
            MoveTo(FarFrom(m_ollie.transform.position), Vector3.forward); // To the other side, looking away
        }

        /// <summary>Entrance, camera back on Ollie: what to do in act 1.</summary>
        public IEnumerator FirstTip() { yield return Tip("Acto 1: te busca a oscuras", "Escóndete y mánchala sin que te vea."); }

        /// <summary>The fight starts.</summary>
        public void Begin()
        {
            if (m_act != Act.Waiting) return; // Once
            if (m_lights.Count == 0) { FindLights(); GoDark(); } // No cinematic
            foreach (var projector in m_projectors) projector.ShowMemory(false); // It has them
            AddGlow(transform); // It shines in the dark
            m_searchPoint = new GameObject("Búsqueda del jefe").transform; m_searchPoint.position = transform.position; // Where it looks
            TuneHunt(8f, 90f, 3f, 0.6f, 4.6f); // Better eyes and faster than a guard
            if (m_cone) m_cone.enabled = true; // Where it looks
            m_act = Act.Hunt; m_boss.SetAct(0); Music(0.88f); // Act 1
        }

        // How dangerous the hunter is (and it forgets Ollie).
        void TuneHunt(float sight, float angle, float speed, float wait, float chase)
        {
            var senses = GetComponent<Senses>(); senses.Set_CentralVisionRadius(sight); senses.Set_CentralVisionAngle(angle); // Eyes
            m_boss.Search(new[] { m_searchPoint }, speed, wait); m_boss.SetChaseSpeed(chase); m_boss.LoseOllie(); // Calm, searching
        }

        // ---------- Every frame (BossReplacement asks) ----------

        /// <summary>What the boss does this frame (it is not blind).</summary>
        public void TickBoss()
        {
            if (m_act == Act.Waiting || m_act == Act.Kneeling || m_act == Act.Over || m_frozen) { if (m_moveset) m_moveset.Halt(); return; } // Still
            if (m_ollieHealth && m_ollieHealth.IsDead) { m_moveset.Halt(); return; } // She is erased
            if (m_moveset.IsBusy || Time.time < m_quietUntil) return; // An attack is playing, or the act has just started
            if (m_act == Act.Hunt) Hunt(); else if (m_act == Act.Copies) Blend(); else Rage(); // This act
        }

        // Act 1: a guard that searches around her, with the spear when it finds her.
        void Hunt()
        {
            if (Time.time >= m_nextSearch) { m_nextSearch = Time.time + 2f; PickSearchPoint(); } // Somewhere near her
            m_boss.RunBrain(); // Sees, hears, searches, chases
            if (m_boss.State == EnemyState.Chase) // It found her
            {
                m_nextGlitch = Time.time + k_glitchEvery; // No jumps while it sees her
                if (Flat(transform.position - m_standingAt).magnitude > 0.5f) { m_standingAt = transform.position; m_standingSince = Time.time; } // Still coming
                if (!m_moveset.TrySweep() && (m_undos > 0 || Time.time > m_standingSince + 1f)) m_moveset.TryThrow(); // Close: a swing. After the undo, or where its body does not fit (the back wall): it throws the spear
            }
            else { m_standingSince = Time.time; if (m_undos > 0 && Time.time >= m_nextGlitch) Glitch(); } // After the undo: it jumps around
        }

        // Comes apart and shows up somewhere else near Ollie, with its back to her.
        void Glitch()
        {
            m_nextGlitch = Time.time + k_glitchEvery; // Until the next one
            for (int i = 0; i < 12; i++)
            {
                Vector3 p = m_ollie.transform.position + Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * Random.Range(6f, 9f); // Never on top of her
                if (!Fits(p) || !NavMesh.SamplePosition(p, out var hit, 0.5f, NavMesh.AllAreas)) continue; // No floor
                BossFx.Burst(transform.position + Vector3.up * 1.6f, 60); // Gone
                MoveTo(hit.position, hit.position - m_ollie.transform.position); // There
                BossFx.Burst(hit.position + Vector3.up * 1.6f, 60); // Here
                if (GameAudio.Instance) GameAudio.Instance.Play(SoundIds.EnemyErased, hit.position, 0.7f, 1.5f); // A clue for the ears
                m_boss.LoseOllie(); m_nextSearch = 0f; // Searches again
                return;
            }
        }

        // Act 2: one more among its copies.
        void Blend()
        {
            m_boss.KeepHunting(m_ollie.transform); // Always after her
            if (TurnFor(transform.position) && m_moveset.TrySweep()) { EndTurn(); return; } // Its turn
            m_moveset.Walk(SlotFor(null), CopySpeed); // Its side of Ollie
        }

        // Act 3: charges again and again.
        void Rage()
        {
            m_boss.KeepHunting(m_ollie.transform); // Always after her
            if (m_moveset.TrySweep()) return; // Too close
            if (Time.time >= m_nextCharge && m_moveset.TryCharge(3f)) { m_nextCharge = Time.time + 1.2f; return; } // Charge
            m_moveset.Walk(m_ollie.transform.position, 3.6f); // Looking for a clear line
        }

        void Update()
        {
            Shortcut(); // Editor tests
            if (!m_ollie) return; // No Ollie
            if (m_act == Act.Waiting && !GetComponent<BossEntrance>() && (m_ollie.transform.position - m_center).sqrMagnitude < 100f) Begin(); // Test scenes without the entrance
            bool seeker = m_act == Act.Hunt && !m_frozen && !m_boss.IsStunned; // Only a hunter shows where it looks
            if (m_act != Act.Waiting) { if (m_cone && m_cone.enabled != seeker) m_cone.enabled = seeker; if (m_label && m_label.activeSelf != seeker) m_label.SetActive(seeker); } // The real one looks like its copies
            if (m_act == Act.Copies && !m_frozen && m_wasBlind && !m_boss.IsStunned) Resplit(); // She missed her chance
            m_wasBlind = m_boss.IsStunned; // For the next frame
            if (m_act == Act.Kneeling && !CinematicDirector.IsPlaying && Time.time >= m_nextCall && m_projectors.Length > 0) // Show where to go
            {
                m_nextCall = Time.time + 1.8f; // Again and again
                FeelPopups.Show("<bounce>" + KeyIcons.E + "</bounce>", Last.transform.position + Vector3.up * 3.4f, Color.white, 1.5f, 1.5f); // Here
            }
        }

        // Somewhere on the floor a few meters from Ollie.
        void PickSearchPoint()
        {
            for (int i = 0; i < 12; i++)
            {
                Vector3 p = m_ollie.transform.position + Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * Random.Range(3.5f, 8f); // Around her
                if (Fits(p) && NavMesh.SamplePosition(p, out var hit, 1f, NavMesh.AllAreas)) { m_searchPoint.position = hit.position; return; } // Walkable
            }
        }

        // ---------- Hits ----------

        /// <summary>Something hit the boss.</summary>
        public void TakeHit(DamageInfo info)
        {
            if (m_act < Act.Hunt || m_act > Act.Broken || m_frozen || m_boss.IsInvulnerable || Time.time < m_stainedAt + 0.25f) return; // Not now
            if (m_boss.IsOpen || info.Type == DamageType.Corrector) { Hurt(); return; } // Blind, dizzy, or a hit it never saw (the corrector checks that)
            if (Blocks(info)) { Blocked(); return; } // It saw the drop coming
            Stain(); // Blind
        }

        // It sees the drop coming: it is after her, she is in front and it is not in the middle of an attack.
        bool Blocks(DamageInfo info)
        {
            if (m_act == Act.Copies || m_boss.State != EnemyState.Chase || m_moveset.IsExposed) return false; // Not looking, or busy
            Vector3 to = info.Origin - transform.position; to.y = 0f; // Toward her
            return Vector3.Angle(transform.forward, to) < k_blockAngle; // In front
        }

        void Blocked()
        {
            FeelPopups.Show("<shake>¡Bloqueada!</shake>", transform.position + Vector3.up * k_popupHeight, k_bossColor, 1.2f, 1.2f); // No
            if (GameAudio.Instance) GameAudio.Instance.Play(SoundIds.CorrectorSwing, transform.position, 1f, 1.5f); // Ting
            if (m_blockTips++ < 2) ScreenToast.Show("Te vio venir. Escóndete, o mánchala <wave>cuando falle un ataque</wave>", k_bossColor, 3.2f); // Why
        }

        // Ink on its face: blind for a moment.
        void Stain()
        {
            m_stainedAt = Time.time; // This drop does not hurt it too
            AddStain(true); AddStain(false); // Face and chest
            m_boss.Stun(k_blindTime); // Cannot see or move
            m_wasBlind = true; // Remember
            FeelPopups.Show("<shake>¡Manchada!</shake>", transform.position + Vector3.up * k_popupHeight, k_inkColor, 1.4f, 1.6f); // Now!
            if (m_boss.Health == Lives) ScreenToast.Show("¡No ve nada! <bounce>¡Pégale!</bounce>", k_inkColor, 2.4f); // First time
        }

        // It loses a life and the next act begins.
        void Hurt()
        {
            m_frozen = true; // Everybody waits
            m_moveset.Interrupt(); m_moveset.Halt(); // No attack
            m_boss.LoseLife(); // Bar, shake, sound
            AddStain(false); // Dirtier
            FeelPopups.Show("<bounce>¡Le dolió!</bounce>", transform.position + Vector3.up * k_popupHeight, k_ollieColor, 1.4f, 1.4f); // Reward
            StartCoroutine(NextAct(m_act == Act.Hunt && m_undos < k_undos)); // Story goes on
        }

        // Lets the hit be felt, then plays the cinematic between acts.
        IEnumerator NextAct(bool undo)
        {
            yield return new WaitForSecondsRealtime(0.9f); // Hit-stop and slow motion
            if (m_ollieHealth && m_ollieHealth.IsDead) yield break; // Too late
            IEnumerator story = undo ? Undo() : m_boss.Health == 2 ? ToCopies() : m_boss.Health == 1 ? ToBroken() : ToKneeling(); // Which one
            if (CinematicDirector.Instance) CinematicDirector.Play(story); else StartCoroutine(story); // Go
        }

        /// <summary>A copy hits Ollie.</summary>
        public void HitOllie(Vector3 from, GameObject source)
        {
            if (!m_ollieHealth || m_ollieHealth.IsDead) return; // Nothing to hit
            m_ollieHealth.TakeDamage(new DamageInfo { Type = DamageType.Corrector, Amount = 1, HitPoint = m_ollie.transform.position, Origin = from, Source = source }); // One heart
            if (GameAudio.Instance) GameAudio.Instance.Play(SoundIds.EnemyAttack, from, 1f, 0.8f); // Hit
            if (GameFeelDirector.Instance) GameFeelDirector.Instance.BossImpact(from, true); // Shake
        }

        // ---------- Act 2: copies ----------

        // One attack at a time, whoever is close enough.
        bool TurnFor(Vector3 from) => !Frozen && Time.time >= m_nextTurn && Flat(m_ollie.transform.position - from).magnitude <= 2.4f;
        void EndTurn() => m_nextTurn = Time.time + 2.2f; // The next one waits

        /// <summary>A copy asks to attack. True = it is its turn.</summary>
        public bool TakeTurn(Vector3 from)
        {
            if (!TurnFor(from)) return false; // Wait
            EndTurn(); // Taken
            return true;
        }

        /// <summary>The side of Ollie each one goes to (null = the real one).</summary>
        public Vector3 SlotFor(BossCopy copy)
        {
            int index = copy ? m_copies.IndexOf(copy) + 1 : 0; // Its number
            float angle = Time.time * 12f + index * 360f / (m_copies.Count + 1); // Around her, slowly turning
            Vector3 p = m_ollie.transform.position + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 1.8f; // Close
            p.z = Mathf.Min(p.z, m_gateZ + 15f); // Out of the back wall
            return NavMesh.SamplePosition(p, out var hit, 1.5f, NavMesh.AllAreas) ? hit.position : m_ollie.transform.position; // Walkable
        }

        /// <summary>A copy is gone.</summary>
        public void Forget(BossCopy copy) => m_copies.Remove(copy);

        // Puts the real one and its copies in shuffled places, with a burst of pixels on each.
        void Split()
        {
            BurstCopies(); ClearStains(); // All clean and identical
            BossFx.Burst(transform.position + Vector3.up * 1.6f); // It comes apart
            var places = Places(k_copies + 1); // Where
            int real = Random.Range(0, places.Count); // Hidden
            for (int i = 0; i < places.Count; i++)
            {
                if (i == real) MoveTo(places[i], m_ollie.transform.position - places[i]); // The real one
                else { var copy = BossCopy.Create(this, m_boss, m_rig, places[i]); AddGlow(copy.transform); m_copies.Add(copy); } // A false one
                BossFx.Burst(places[i] + Vector3.up * 1.6f); // Pixels
            }
            m_nextTurn = Time.time + 1.5f; // A moment to look
        }

        // The stain wore off without a hit: it cleans itself and copies itself again.
        void Resplit()
        {
            FeelPopups.Show("<shake>¡Otra vez!</shake>", transform.position + Vector3.up * k_popupHeight, k_bossColor, 1.2f, 1.2f); // Again
            Split();
        }

        // Points around the middle, away from Ollie.
        List<Vector3> Places(int count)
        {
            var list = new List<Vector3>();
            float start = Random.value * 360f; // Any turn
            for (int i = 0; i < 60 && list.Count < count; i++)
            {
                Vector3 p = m_center + Quaternion.Euler(0f, start + i * 360f / count + (i / count) * 25f, 0f) * Vector3.forward * 5.2f; // Around the middle
                if (Flat(p - m_ollie.transform.position).magnitude < 4f || !NavMesh.SamplePosition(p, out var hit, 1.5f, NavMesh.AllAreas)) continue; // Too close to her
                bool taken = false; foreach (var other in list) if ((other - hit.position).sqrMagnitude < 4f) taken = true; // Apart
                if (!taken) list.Add(hit.position);
            }
            if (list.Count == 0) list.Add(transform.position); // Where it stands
            return list;
        }

        void BurstCopies() { foreach (var copy in m_copies.ToArray()) if (copy) copy.Burst(); m_copies.Clear(); } // All gone

        // ---------- Between acts (the level is paused) ----------

        // Act 1: the first hit does not count, it undoes it like any drawing program. After that it is more dangerous.
        IEnumerator Undo()
        {
            m_undos++; // One less to undo
            yield return Look(BossSays("¿Un error? Qué ternura. Yo solo hago..."), false); // Mocks her
            ClearStains(); BossFx.Burst(Chest, 140); // Clean
            if (GameAudio.Instance) GameAudio.Instance.Play(SoundIds.EnemyErased, null, 1f, 1.6f); // Pop
            yield return CinematicDirector.Instance ? CinematicDirector.Instance.Read(BossSays("<size=130%><shake>¡Ctrl + Z!</shake></size>")) : null; // Undone
            EndLook(); // Pose off
            MoveTo(FarFrom(m_ollie.transform.position), Vector3.forward); BossFx.Burst(Chest); // To the other side
            yield return Back(); // Camera on Ollie
            yield return Tip("Deshizo tu golpe", "Ya no puede volver a hacerlo, pero ahora es más rápida: ¡mánchala otra vez!");
            TuneHunt(9.5f, 100f, 3.6f, 0.4f, 5.2f); m_nextGlitch = Time.time + k_glitchEvery; // Harder
            m_boss.RestoreLife(); // The bar fills again
            Resume(0.95f); // Go
        }

        IEnumerator ToCopies()
        {
            yield return GiveBack(0, OllieSays("¡Este es mío! Así nací: a mano, con lápiz y con errores.")); // Her first drawing
            StartCoroutine(Lights(0.4f, new Color(0.12f, 0.12f, 0.2f), 0.5f)); // Some light: they must be seen
            BossFx.Burst(Chest); MoveTo(FarFrom(m_ollie.transform.position, 4f), m_ollie.transform.position - transform.position); ClearStains(); // Clean again
            yield return Look(BossSays("Quédatelo. Yo puedo hacer todas las copias que quiera."), true); // Threat
            m_act = Act.Copies; m_boss.SetAct(1); m_boss.KeepHunting(m_ollie.transform); Split(); // Five of them
            if (m_label) m_label.SetActive(false); // All the same
            yield return Show(m_center, 1.5f, 2f); // All of them
            if (CinematicDirector.Instance) yield return CinematicDirector.Instance.Hold(1.2f); // Look
            yield return Back(); // Camera on Ollie
            yield return Tip("Acto 2: se copia", "Solo una es real. ¡La mancha no se copia!");
            m_nextTurn = Time.time + 1.5f; Resume(1f); // Go
        }

        IEnumerator ToBroken()
        {
            BurstCopies(); // Alone again
            yield return GiveBack(1, OllieSays("Mi primer show. El público no quería algo perfecto: me quería a mí.")); // The star
            StartCoroutine(Lights(1f, new Color(0.5f, 0.1f, 0.15f), 0.5f)); // Red
            if (GameFeelDirector.Instance) GameFeelDirector.Instance.BossRoar(transform.position); // It shakes
            yield return Look(BossSays("<shake>¡Basta!</shake> ¡Yo NO me equivoco!"), true); // It breaks
            yield return Back(); // Camera on Ollie
            yield return Tip("Acto 3: se rompe", "Va a embestir: ¡hazla chocar y pégale!");
            m_act = Act.Broken; m_boss.SetAct(2); m_nextCharge = Time.time + 1f; Resume(1.12f); // Go
        }

        IEnumerator ToKneeling()
        {
            yield return GiveBack(2, OllieSays("Y mis días detrás de cámaras. Ya no te queda nada mío.")); // Behind the scenes
            StartCoroutine(Lights(1f, m_ambient, 0.8f)); // Back to normal
            MoveTo(Flat(m_ollie.transform.position - m_center).magnitude > 2.5f ? m_center : FarFrom(m_ollie.transform.position, 4f), m_ollie.transform.position - m_center); // Middle of the stage
            if (m_rig) { m_rig.UseUnscaledTime(true); m_rig.Perform(m_rig.StunnedState, 99999f, 0.6f); } // On its knees
            yield return Show(transform.position, 0.92f, 3.7f); // It
            if (CinematicDirector.Instance) yield return CinematicDirector.Instance.Read(BossSays("Sin tus recuerdos... no soy nadie.")); // Empty
            m_act = Act.Kneeling; // Waiting for Ollie
            Last.Ask("E · Mostrarle tu último cuadro", () => { if (CinematicDirector.Instance) CinematicDirector.Play(Finale()); else StartCoroutine(Finale()); }); // The end
            yield return Back(); // Camera on Ollie
            yield return Tip("El último cuadro", "Muéstrale el único recuerdo que no pudo copiar. Ve al proyector apagado.");
            if (m_rig) m_rig.UseUnscaledTime(false);
            Resume(0.75f); // Ollie moves, the boss does not
        }

        IEnumerator Finale()
        {
            m_frozen = true; // Nothing else happens
            yield return Memory(m_projectors.Length - 1, OllieSays("Mi último cuadro. Nunca salió al aire: por eso no lo pudiste copiar.")); // The last frame
            if (m_rig) m_rig.UseUnscaledTime(true);
            yield return Show(transform.position, 0.92f, 3.7f); // It
            if (CinematicDirector.Instance) yield return CinematicDirector.Instance.Read(BossSays("Es hermoso... y no es mío.")); // It understands
            yield return ComeUndone(); // Gone
            StartCoroutine(Lights(1f, m_ambient, 0.8f)); // Back to normal
            yield return Back(); // Camera on Ollie
            if (m_rig) { m_rig.StopPerforming(); m_rig.UseUnscaledTime(false); }
            m_act = Act.Over; Music(1f); // The end
            m_boss.Beat(); // Dissolves, drops the tape and the vault opens
        }

        // 09/12: it plays its death pose, then its drawing comes apart into pixels and ink that float away (real time). Before, it shrank to nothing.
        IEnumerator ComeUndone()
        {
            if (m_label) m_label.SetActive(false); // No "!"
            if (m_cone) m_cone.enabled = false; // No light on the floor
            if (m_rig && m_rig.HasDeathClip) // Death pose
            {
                m_rig.UseUnscaledTime(true); m_rig.Perform(m_rig.DeathState, 99999f, 1f); // Falls
                for (float t = 0f; t < m_rig.DeathTime; t += Time.unscaledDeltaTime) yield return null; // Whole clip
                m_rig.SetMoveSpeed(0f); // Holds the last frame
            }
            for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime) yield return null; // A breath on the floor
            var parts = m_visual ? m_visual.GetComponentsInChildren<SpriteRenderer>() : new SpriteRenderer[0]; // Its drawing and the stains on it
            var colors = new Color[parts.Length]; for (int i = 0; i < parts.Length; i++) colors[i] = parts[i].color; // Starting colours
            Bounds body = new Bounds(transform.position + Vector3.up * 1.4f, new Vector3(2f, 2.8f, 0.5f)); // Fallback size
            bool first = true; foreach (var part in parts) if (part.enabled && part.sprite) { if (first) { body = part.bounds; first = false; } else body.Encapsulate(part.bounds); } // Real size
            const float seconds = 2f; // How long it takes
            BossFx.Dust(body, seconds); // Pixels and ink float away
            for (float t = 0f, next = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = t / seconds; // 0..1
                if (t >= next) // Every moment a bit breaks off
                {
                    next += 0.3f; // Next one
                    BossFx.Burst(body.center + Vector3.Scale(body.extents, new Vector3(Random.Range(-0.7f, 0.7f), Random.Range(-0.6f, 0.8f), 0f)), 18); // A piece
                    if (GameAudio.Instance) GameAudio.Instance.Play(SoundIds.EnemyErased, null, 0.7f, 1f + k * 0.5f); // Crackle
                }
                float alpha = 1f - Mathf.SmoothStep(0f, 1f, (k - 0.15f) / 0.8f); // Fades out
                if (Random.value < 0.12f * (1f - k)) alpha *= 0.4f; // Glitch flicker
                if (m_rig) m_rig.SetFade(alpha); // Its parts
                for (int i = 0; i < parts.Length; i++) if (parts[i] && !(m_rig && parts[i].transform.IsChildOf(m_rig.transform))) { var c = colors[i]; c.a *= alpha; parts[i].color = c; } // Stains and the rest
                yield return null;
            }
            BossFx.Burst(body.center, 80); // Last pop
            if (m_rig) m_rig.SetFade(0f); // Gone
            foreach (var part in parts) if (part) part.enabled = false; // Nothing left
        }

        BossProjector Last => m_projectors[m_projectors.Length - 1]; // The one of the end

        // It loses a memory: the picture comes out of its chest and flies back to its projector.
        IEnumerator GiveBack(int index, string caption)
        {
            if (index < 0 || index >= m_projectors.Length) yield break; // Missing
            var projector = m_projectors[index];
            if (m_darkness) m_darkness.Set(false); // The dark is over
            Dim(); // Like in a cinema
            yield return Show(transform.position, 0.92f, 3.7f); // It
            FeelPopups.Show("<bounce>¡Recuerdo recuperado!</bounce>", transform.position + Vector3.up * 1.2f, k_ollieColor, 1.5f, 1.9f); // What happened
            BossFx.Burst(Chest, 60); // It comes off
            Vector3 up = Chest + Vector3.up * 2.4f - Vector3.forward * 1.2f; // Over its head, toward the camera
            yield return Fly(projector, Chest, up, 0.1f, 0.8f, 1f); // Out
            StartCoroutine(Fly(projector, up, projector.Picture ? projector.Picture.transform.position : projector.ScreenPoint, 0.8f, 1f, 1.1f)); // Home
            yield return Memory(index, caption); // The camera follows it
        }

        // A projector turns on and shows one of her memories.
        IEnumerator Memory(int index, string caption)
        {
            if (index < 0 || index >= m_projectors.Length) yield break; // Missing
            var projector = m_projectors[index];
            var director = CinematicDirector.Instance;
            Dim(); // Like in a cinema
            if (director) yield return director.ShotOf(projector.ScreenPoint, null, 0.45f, 0.72f, -1f, 3.2f); // Camera there
            projector.TurnOn(); // Light
            if (director) yield return director.Read(caption); // What it means to her
        }

        // Lights out: only Ollie and the boss can be seen.
        void GoDark()
        {
            StartCoroutine(Lights(k_dark, k_darkAmbient, 0.35f)); // Lamps
            if (!m_darkness) m_darkness = BossDarkness.Create(m_ollie.transform, transform, Torso); // Cover
            if (m_darkness) m_darkness.Set(true);
        }

        // Lights down.
        void Dim() { if (m_lights.Count > 0) StartCoroutine(Lights(0.06f, new Color(0.07f, 0.07f, 0.13f), 0.6f)); }

        // The picture of a memory flies from one point to another (real time).
        IEnumerator Fly(BossProjector projector, Vector3 from, Vector3 to, float fromSize, float toSize, float seconds)
        {
            var picture = projector.Picture; if (!picture) yield break; // Nothing to show
            var go = new GameObject("Recuerdo volando"); // Its picture
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = picture.sprite; sr.sharedMaterial = picture.sharedMaterial; sr.color = picture.color; sr.flipX = picture.flipX; sr.sortingOrder = 70; // Over everything
            go.transform.rotation = picture.transform.rotation; // Same angle
            for (float t = 0f, next = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds); // Smooth
                go.transform.position = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * Mathf.Min(2f, (to - from).magnitude * 0.2f); // Arc
                go.transform.localScale = picture.transform.lossyScale * Mathf.Lerp(fromSize, toSize, k); // Size
                if (t >= next) { next += 0.2f; BossFx.Burst(go.transform.position, 4); } // Trail
                yield return null;
            }
            Destroy(go); // Arrived
        }

        // Middle of its chest as drawn.
        Vector3 Chest
        {
            get
            {
                var torso = Torso; // Drawn part
                return torso ? torso.bounds.center : transform.position + Vector3.up * 1.6f; // Or about there
            }
        }

        // The chest of its drawing (null in another drawing).
        SpriteRenderer Torso
        {
            get
            {
                if (m_rig) foreach (var part in m_rig.GetComponentsInChildren<SpriteRenderer>()) if (part.name == "Torso") return part; // BossCompo name
                return null;
            }
        }

        // The camera looks at the boss while it speaks.
        IEnumerator Look(string caption, bool end)
        {
            if (m_rig) { m_rig.UseUnscaledTime(true); m_rig.Perform(m_rig.CallState, 999f, 1f); } // Pose
            yield return Show(transform.position, 0.92f, 3.7f); // It
            if (CinematicDirector.Instance) yield return CinematicDirector.Instance.Read(caption); // Line
            if (end) EndLook(); // Done
        }

        void EndLook() { if (m_rig) { m_rig.StopPerforming(); m_rig.UseUnscaledTime(false); } } // Normal pose

        // A camera shot.
        IEnumerator Show(Vector3 at, float distance, float height)
        {
            if (CinematicDirector.Instance) yield return CinematicDirector.Instance.ShotOf(at, null, 0.01f, distance, -1f, height); // Frame it
        }

        // Camera back to Ollie (still paused).
        IEnumerator Back()
        {
            if (CinematicDirector.Instance) yield return CinematicDirector.Instance.ReturnToPlayer();
        }

        // What to do now: a title and one sentence.
        IEnumerator Tip(string title, string text)
        {
            if (CinematicDirector.Instance) yield return CinematicDirector.Instance.Read($"<color=#FFDB59>{title}</color>\n{text}");
        }

        // On with the fight.
        void Resume(float music)
        {
            Music(music);
            m_wasBlind = false; m_frozen = false; m_quietUntil = Time.time + 0.9f; // Go
        }

        static string BossSays(string text) => $"<color=#{ColorUtility.ToHtmlStringRGB(k_bossColor)}>El Reemplazo</color>\n{text}"; // Who speaks
        static string OllieSays(string text) => $"<color=#{ColorUtility.ToHtmlStringRGB(k_ollieColor)}>Ollie</color>\n{text}"; // Who speaks

        // ---------- Look ----------

        struct Lamp { public Light light; public float intensity; } // One light and how bright it was
        readonly List<Lamp> m_lights = new List<Lamp>(); // Lights of the arena
        Color m_ambient; // Ambient light at rest
        float m_level = 1f; // Lights now (1 = normal)
        readonly List<Renderer> m_pools = new List<Renderer>(); // Circles of light painted on the floor
        readonly List<LastFrame.Visual.LightFlicker> m_flickers = new List<LastFrame.Visual.LightFlicker>(); // Failing lights (they turn the circles on again)
        int m_lightsRun; // Only the last change counts

        // Remembers the lights of the arena.
        void FindLights()
        {
            if (m_lights.Count > 0) return; // Once
            m_ambient = RenderSettings.ambientLight; // At rest
            foreach (var l in FindObjectsByType<Light>())
                if (l.type == LightType.Directional || (InArena(l.transform.position) && !l.transform.IsChildOf(transform))) m_lights.Add(new Lamp { light = l, intensity = l.intensity });
            foreach (var r in FindObjectsByType<MeshRenderer>()) if (r.name.StartsWith("Zona de luz") && InArena(r.transform.position)) m_pools.Add(r); // Floor circles
            foreach (var f in FindObjectsByType<LastFrame.Visual.LightFlicker>()) if (InArena(f.transform.position)) m_flickers.Add(f); // Failing lights
        }

        // Brings every light to a level (real time).
        IEnumerator Lights(float level, Color ambient, float seconds)
        {
            int run = ++m_lightsRun; float from = m_level; Color fromAmbient = RenderSettings.ambientLight; // From here
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (run != m_lightsRun) yield break; // Another change started
                SetLights(Mathf.Lerp(from, level, t / seconds), Color.Lerp(fromAmbient, ambient, t / seconds));
                yield return null;
            }
            SetLights(level, ambient); // Exact
        }

        void SetLights(float level, Color ambient)
        {
            m_level = level; RenderSettings.ambientLight = ambient;
            foreach (var lamp in m_lights) if (lamp.light) lamp.light.intensity = lamp.intensity * level;
            foreach (var f in m_flickers) if (f && f.enabled != level > 0.9f) f.enabled = level > 0.9f; // Quiet in the dark
            foreach (var p in m_pools) if (p) p.enabled = level > 0.5f; // No light, no circle
        }

        // Cold light around it (and around its copies).
        static void AddGlow(Transform owner)
        {
            var go = new GameObject("Brillo digital"); go.transform.SetParent(owner, false); go.transform.localPosition = Vector3.up * 1.3f; // Chest
            var l = go.AddComponent<Light>(); l.type = LightType.Point; l.range = 6f; l.intensity = 5f; l.color = BossFx.Pixel; // Cyan
        }

        // Ink stain on its face or its chest, glued to that bone of the drawing.
        void AddStain(bool face)
        {
            if (!m_rig) return; // No drawing
            Transform part = null, bone = null; // Drawing part and the bone that moves it
            foreach (var t in m_rig.GetComponentsInChildren<Transform>()) { if (t.name == (face ? "cabeza" : "Torso")) part = t; if (t.name == (face ? "bone_4" : "bone_3")) bone = t; } // BossCompo names
            if (!part || !bone) return; // Another drawing
            float size = face ? 0.72f : 0.62f; // Meters
            var go = new GameObject("Mancha"); go.transform.SetParent(bone, false); // Moves with it
            go.transform.position = part.GetComponent<SpriteRenderer>().bounds.center + m_rig.transform.right * Random.Range(-0.15f, 0.15f) + m_rig.transform.up * (face ? 0f : Random.Range(-0.5f, 0.15f)); // Middle of the part
            go.transform.rotation = m_rig.transform.rotation * Quaternion.Euler(0f, 0f, Random.value * 360f); // Facing the camera, any turn
            Vector3 scale = bone.lossyScale; go.transform.localScale = new Vector3(size / Mathf.Abs(scale.x), size / Mathf.Abs(scale.y), 1f); // Real size
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = BossFx.Splat; sr.color = BossFx.Ink; sr.sortingOrder = 45; // Over its drawing
            m_stains.Add(go);
        }

        void ClearStains() { foreach (var s in m_stains) if (s) { s.transform.SetParent(null); s.SetActive(false); Destroy(s); } m_stains.Clear(); } // Perfect again (out of the drawing now: the copies are made from it)

        static void Music(float pitch) { if (GameAudio.Instance) GameAudio.Instance.MusicPitch = pitch; } // Slower in the dark, faster when it breaks

        // ---------- Helpers ----------

        // Moves the boss at once.
        void MoveTo(Vector3 point, Vector3 look)
        {
            if (m_boss.NavAgent && NavMesh.SamplePosition(point, out var hit, 3f, NavMesh.AllAreas)) m_boss.NavAgent.Warp(hit.position); // On the floor
            look.y = 0f; if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look); // Facing
        }

        // A place of the arena far from a point (and at least that far).
        Vector3 FarFrom(Vector3 point, float atLeast = 0f)
        {
            Vector3 best = m_center; float bestDistance = -1f; // Farthest so far
            foreach (var offset in new[] { new Vector3(0f, 0f, 4f), new Vector3(-7f, 0f, 2f), new Vector3(7f, 0f, 2f), Vector3.zero, new Vector3(-6f, 0f, -3f), new Vector3(6f, 0f, -3f) })
            {
                float d = Flat(m_center + offset - point).magnitude; // How far
                if (atLeast > 0f && d >= atLeast) return m_center + offset; // Good enough
                if (d > bestDistance) { bestDistance = d; best = m_center + offset; } // Farther
            }
            return best;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; } // On the floor

        // Editor only: F8 erases the guards and leaves Ollie at the door of the arena, with weapons and ink.
        void Shortcut()
        {
#if UNITY_EDITOR
            var keyboard = UnityEngine.InputSystem.Keyboard.current; // Keys
            if (keyboard == null || !keyboard.f8Key.wasPressedThisFrame || !m_ollie || BossGate.IsSealed) return; // Not now
            foreach (var guard in FindObjectsByType<EnemyAI>()) if (guard != m_boss) guard.Dismiss(); // No guards
            BossGate.ForceOpen(); // 10/12: the door opens with floor buttons now
            LastFrame.Weapons.WeaponUnlocks.Unlock(LastFrame.Weapons.WeaponId.Corrector); LastFrame.Weapons.WeaponUnlocks.Unlock(LastFrame.Weapons.WeaponId.Pen); // Armed
            var ink = m_ollie.GetComponent<InkAmmo>(); if (ink) ink.SetInk(ink.Max); // Ink
            var body = m_ollie.GetComponent<CharacterController>(); body.enabled = false; m_ollie.transform.position = new Vector3(m_center.x, 0.1f, m_gateZ - 3f); body.enabled = true; // At the door
#endif
        }
    }
}
