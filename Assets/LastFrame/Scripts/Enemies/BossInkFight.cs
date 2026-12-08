using System.Collections; // Coroutines
using System.Collections.Generic; // Lists
using LastFrame.Audio; // GameAudio, SoundIds
using LastFrame.Collectibles; // InkPickup
using LastFrame.Core; // DamageInfo, IDamageable, GameplayLock
using LastFrame.GameFeel; // CinematicDirector, FeelPopups, ScreenToast, InkSwitch, KeyIcons
using LastFrame.Level; // BossGate, BossProjector
using LastFrame.Player; // PlayerMovement, PlayerHealth, InkAmmo
using Senses2026; // Senses
using UnityEngine; // MonoBehaviour
using UnityEngine.AI; // NavMesh

namespace LastFrame.Enemies // Enemy scripts of Last Frame
{
    /// <summary>
    /// 08/12 prototype of the boss fight, "Mancha la copia": it is the perfect copy and Ollie stains it.
    /// One rule: the ink blinds it, and while it is blind (or dizzy, or hit from behind without being seen) any hit takes a life.
    /// If it is looking at her it blocks the ink, so she throws it from hiding or after it misses an attack.
    ///  · Act 1, it hunts her: lights out, it behaves like a guard (sees, hears, searches). Hide and stain it.
    ///  · Act 2, it copies itself: three identical ones. The ink bursts the false ones and stains the real one.
    ///  · Act 3, it breaks: lights on, it charges. Dodge so it crashes.
    ///  · End: on its knees. Ollie shows it her last memory on a projector and it comes undone.
    /// Each life lost turns on a projector with one of her memories. BossReplacement adds this component and asks it what to do.
    /// Untick "Use Ink Fight" on the boss to play the old fight. In the editor, F8 goes straight to the boss.
    /// </summary>
    public class BossInkFight : MonoBehaviour // New boss fight
    {
        public const int Lives = 3; // Same as Ollie's hearts

        enum Act { Waiting, Hunt, Copies, Broken, Kneeling, Over } // Parts of the fight

        const float k_blindTime = 3f; // Seconds blind after a stain
        const float k_blockAngle = 75f; // Half angle in front of it where it blocks the ink
        const float k_popupHeight = 4.6f; // Words over its head
        const int k_copies = 2; // False ones in act 2 (three in total)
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
        float m_nextTurn; // Act 2: next one to attack
        float m_nextCharge; // Act 3
        float m_stainedAt = -9f; // Last stain (the same drop does not hurt it too)
        bool m_wasBlind; int m_blockTips; float m_nextCall; // Small memories

        /// <summary>Name of the act for the boss bar.</summary>
        public string ActName => m_act == Act.Hunt ? "Te busca" : m_act == Act.Copies ? "Se copia" : m_act == Act.Broken ? "Se rompe" : "El Reemplazo";
        /// <summary>Nobody attacks now (cinematics, between acts).</summary>
        public bool Frozen => m_frozen || m_act != Act.Copies || CinematicDirector.IsPlaying || (m_ollieHealth && m_ollieHealth.IsDead);
        /// <summary>It is hiding among its copies.</summary>
        public bool IsAmongCopies => m_act == Act.Copies;
        public float CopySpeed => 3.1f; // Act 2: a bit faster than walking
        public Transform Ollie => m_ollie.transform; // Target

        bool IsOn => m_boss && m_boss.InkFight == this; // This is the fight being played

        // ---------- Set up ----------

        void Start()
        {
            m_boss = GetComponent<BossReplacement>(); m_moveset = GetComponent<BossMoveset>(); m_rig = GetComponentInChildren<BossRigAnimator>(true); // Boss
            m_ollie = FindAnyObjectByType<PlayerMovement>(); if (m_ollie) m_ollieHealth = m_ollie.GetComponent<PlayerHealth>(); // Ollie
            m_center = transform.position; // Middle of the arena
            var gate = FindAnyObjectByType<BossGate>(); m_gateZ = gate ? gate.transform.position.z : m_center.z - 9f; // Entrance
            BossProjector.Scripted = IsOn; // Who drives the projectors (they stay lit after it is beaten)
            if (!IsOn) return; // Old fight
            m_cone = GetComponent<VisionConeDisplay>(); // Light on the floor
            m_visual = transform.Find("Visual2D"); // Drawing
            var label = m_visual ? m_visual.Find("Label") : null; if (label) m_label = label.gameObject; // "!"
            if (m_moveset) m_moveset.Tune(30f, 3f, 1f, "¡Chocó! <bounce>¡Pégale ahora!</bounce>", 0.75f); // Numbers of this fight
            CleanArena(); // Nothing that confuses
        }

        // True for a point inside the arena.
        bool InArena(Vector3 p) => p.z > m_gateZ + 0.3f && p.z < m_gateZ + 18.3f && Mathf.Abs(p.x - m_center.x) < 14.6f;

        // The ink buttons, the camera and the old use of the projectors make no sense here. Ink pots that come back do.
        void CleanArena()
        {
            foreach (var button in FindObjectsByType<InkSwitch>()) if (InArena(button.transform.position - Vector3.forward * 0.5f)) button.gameObject.SetActive(false); // Rewind buttons
            foreach (var alarm in FindObjectsByType<CameraAlarm>())
            {
                if (!InArena(alarm.transform.position)) continue; // Outside
                Transform root = alarm.transform; // Up to the whole camera, without taking others with it
                while (root.parent && !root.parent.name.StartsWith("---") && root.parent.GetComponentsInChildren<CameraAlarm>(true).Length <= 1) root = root.parent;
                root.gameObject.SetActive(false); // No one left to call
            }
            m_projectors = FindObjectsByType<BossProjector>(); // All of them
            System.Array.Sort(m_projectors, (a, b) => string.CompareOrdinal(a.name, b.name)); // Proyector 1, 2, 3, 4
            var pot = FindAnyObjectByType<InkPickup>(FindObjectsInactive.Include); // Any ink pot of the set
            if (!pot) return; // None to copy
            foreach (var at in new[] { new Vector3(0f, 0f, 69f), new Vector3(-12f, 0f, 60f), new Vector3(11.5f, 0f, 60f) }) // Three corners
            {
                if (!NavMesh.SamplePosition(at, out var hit, 2f, NavMesh.AllAreas)) continue; // No floor
                var copy = Instantiate(pot, hit.position, pot.transform.rotation); // Ink pot
                copy.name = "Tintero de la arena"; copy.RespawnAfter = 6f; copy.gameObject.SetActive(true); // Comes back
            }
        }

        // ---------- Start of the fight (BossEntrance) ----------

        /// <summary>End of the entrance cinematic: it turns the lights off and disappears.</summary>
        public IEnumerator Opening()
        {
            var director = CinematicDirector.Instance; // Camera already on it
            director.ShowCaption(BossSays("¿Sabes qué pasa cuando se apagan los reflectores?")); // Threat
            yield return director.Hold(2.4f);
            FindLights(); // What to turn off
            if (GameAudio.Instance) GameAudio.Instance.Play(SoundIds.DoorLocked, null, 1f, 0.6f); // Switch
            StartCoroutine(Lights(0.03f, new Color(0.055f, 0.06f, 0.13f), 0.35f)); // Dark
            director.ShowCaption(BossSays("<wave>Que nadie te recuerda.</wave>")); // Why it matters
            yield return director.Hold(2.2f);
            director.HideCaption();
            BossFx.Burst(transform.position + Vector3.up * 1.6f); // Gone
            MoveTo(FarFrom(m_ollie.transform.position), Vector3.forward); // To the other side, looking away
            yield return director.Hold(0.4f);
        }

        /// <summary>The fight starts.</summary>
        public void Begin()
        {
            if (m_act != Act.Waiting) return; // Once
            if (m_lights.Count == 0) { FindLights(); StartCoroutine(Lights(0.03f, new Color(0.055f, 0.06f, 0.13f), 0.35f)); } // No cinematic
            AddGlow(transform); // It shines in the dark
            m_searchPoint = new GameObject("Búsqueda del jefe").transform; m_searchPoint.position = transform.position; // Where it looks
            var senses = GetComponent<Senses>(); senses.Set_CentralVisionRadius(7f); senses.Set_CentralVisionAngle(80f); // Better eyes than a guard
            m_boss.Search(new[] { m_searchPoint }, 2.6f, 0.8f); m_boss.SetChaseSpeed(4.2f); m_boss.LoseOllie(); // Calm, searching
            if (m_cone) m_cone.enabled = true; // Where it looks
            m_act = Act.Hunt; m_boss.SetAct(0); Music(0.88f); // Act 1
            ScreenToast.Show("Te busca a oscuras. Escóndete y <wave>mánchalo con tinta</wave> sin que te vea", k_inkColor, 3.8f); // What to do
        }

        // ---------- Every frame (BossReplacement asks) ----------

        /// <summary>What the boss does this frame (it is not blind).</summary>
        public void TickBoss()
        {
            if (m_act == Act.Waiting || m_act == Act.Kneeling || m_act == Act.Over || m_frozen) { if (m_moveset) m_moveset.Halt(); return; } // Still
            if (m_ollieHealth && m_ollieHealth.IsDead) { m_moveset.Halt(); return; } // She is erased
            if (m_moveset.IsBusy) return; // An attack is playing
            if (m_act == Act.Hunt) Hunt(); else if (m_act == Act.Copies) Blend(); else Rage(); // This act
        }

        // Act 1: a guard that searches around her, with the spear when it finds her.
        void Hunt()
        {
            if (Time.time >= m_nextSearch) { m_nextSearch = Time.time + 2.5f; PickSearchPoint(); } // Somewhere near her
            m_boss.RunBrain(); // Sees, hears, searches, chases
            if (m_boss.State == EnemyState.Chase) m_moveset.TrySweep(); // Close: the spear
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
            if (!IsOn || !m_ollie) return; // Old fight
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
                if (InArena(p) && NavMesh.SamplePosition(p, out var hit, 1f, NavMesh.AllAreas)) { m_searchPoint.position = hit.position; return; } // Walkable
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
            if (m_blockTips++ < 2) ScreenToast.Show("Te vio venir. Escóndete, o mánchalo <wave>cuando falle un ataque</wave>", k_bossColor, 3.2f); // Why
        }

        // Ink on its face: blind for a moment.
        void Stain()
        {
            m_stainedAt = Time.time; // This drop does not hurt it too
            AddStain(true); AddStain(false); // Face and chest
            m_boss.Stun(k_blindTime); // Cannot see or move
            m_wasBlind = true; // Remember
            FeelPopups.Show("<shake>¡Manchado!</shake>", transform.position + Vector3.up * k_popupHeight, k_inkColor, 1.4f, 1.6f); // Now!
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
            StartCoroutine(NextAct()); // Story goes on
        }

        // Lets the hit be felt, then plays the cinematic between acts.
        IEnumerator NextAct()
        {
            yield return new WaitForSecondsRealtime(0.9f); // Hit-stop and slow motion
            if (m_ollieHealth && m_ollieHealth.IsDead) yield break; // Too late
            IEnumerator story = m_boss.Health == 2 ? ToCopies() : m_boss.Health == 1 ? ToBroken() : ToKneeling(); // Which one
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
            return NavMesh.SamplePosition(p, out var hit, 1.5f, NavMesh.AllAreas) ? hit.position : m_ollie.transform.position; // Walkable
        }

        /// <summary>A copy is gone.</summary>
        public void Forget(BossCopy copy) => m_copies.Remove(copy);

        // Puts the real one and its copies in three shuffled places, with a burst of pixels on each.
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
            for (int i = 0; i < 24 && list.Count < count; i++)
            {
                Vector3 p = m_center + Quaternion.Euler(0f, start + i * 360f / count + (i / count) * 25f, 0f) * Vector3.forward * 4.2f; // Around the middle
                if (Flat(p - m_ollie.transform.position).magnitude < 4f || !NavMesh.SamplePosition(p, out var hit, 1.5f, NavMesh.AllAreas)) continue; // Too close to her
                bool taken = false; foreach (var other in list) if ((other - hit.position).sqrMagnitude < 4f) taken = true; // Apart
                if (!taken) list.Add(hit.position);
            }
            if (list.Count == 0) list.Add(transform.position); // Where it stands
            return list;
        }

        void BurstCopies() { foreach (var copy in m_copies.ToArray()) if (copy) copy.Burst(); m_copies.Clear(); } // All gone

        // ---------- Between acts (the level is paused) ----------

        IEnumerator ToCopies()
        {
            yield return Memory(0, OllieSays("Así nací: a mano, con lápiz... <wave>y con errores.</wave>")); // Her first drawing
            StartCoroutine(Lights(0.4f, new Color(0.12f, 0.12f, 0.2f), 0.5f)); // Some light: they must be seen
            BossFx.Burst(transform.position + Vector3.up * 1.6f); MoveTo(FarFrom(m_ollie.transform.position, 4f), m_ollie.transform.position - transform.position); ClearStains(); // Clean again
            yield return Look(BossSays("¿Uno solo? <shake>Yo puedo ser todos los que quiera.</shake>"), 2.8f); // Threat
            m_act = Act.Copies; m_boss.SetAct(1); m_boss.KeepHunting(m_ollie.transform); Split(); // Three of them
            if (m_label) m_label.SetActive(false); // All the same
            yield return Show(m_center, null, 1.4f, 1.15f, 2.4f); // All three
            yield return Done(1f); // Act 2
            ScreenToast.Show("Solo uno es el real. <wave>La mancha no se puede copiar</wave>", k_inkColor, 3.6f); // What to do
        }

        IEnumerator ToBroken()
        {
            BurstCopies(); // Alone again
            yield return Memory(1, OllieSays("El público no quería algo perfecto. <wave>Me quería a mí.</wave>")); // The star
            StartCoroutine(Lights(1f, new Color(0.5f, 0.1f, 0.15f), 0.5f)); // Red
            if (GameFeelDirector.Instance) GameFeelDirector.Instance.BossRoar(transform.position); // It shakes
            yield return Look(BossSays("<shake>¡Basta! ¡Yo NO me equivoco!</shake>"), 2.6f); // It breaks
            m_act = Act.Broken; m_boss.SetAct(2); m_nextCharge = Time.time + 1f; // Act 3
            yield return Done(1.12f);
            ScreenToast.Show("¡Va a embestir! Esquívalo para que <wave>choque</wave>, y pégale", k_bossColor, 3.2f); // What to do
        }

        IEnumerator ToKneeling()
        {
            yield return Memory(2, OllieSays("Yo me equivoqué mil veces. <wave>De eso están hechos mis recuerdos.</wave>")); // Behind the scenes
            StartCoroutine(Lights(1f, m_ambient, 0.8f)); // Back to normal
            MoveTo(Flat(m_ollie.transform.position - m_center).magnitude > 2.5f ? m_center : FarFrom(m_ollie.transform.position, 4f), m_ollie.transform.position - m_center); // Middle of the stage
            if (m_rig) { m_rig.UseUnscaledTime(true); m_rig.Perform(m_rig.StunnedState, 99999f, 0.6f); } // On its knees
            yield return Show(transform.position, BossSays("Yo... <wave>no tengo ninguno.</wave>"), 3f, 0.92f, 3.7f); // Nothing left
            m_act = Act.Kneeling; Music(0.75f); // Waiting for Ollie
            Last.Ask("E · Mostrarle tu último recuerdo", () => { if (CinematicDirector.Instance) CinematicDirector.Play(Finale()); else StartCoroutine(Finale()); }); // The end
            if (CinematicDirector.Instance) yield return CinematicDirector.Instance.ReturnToPlayer();
            if (m_rig) m_rig.UseUnscaledTime(false);
            m_frozen = false; // Ollie moves, the boss does not
            ScreenToast.Show("Muéstrale tu <wave>último recuerdo</wave> en el proyector", k_ollieColor, 3.6f); // What to do
        }

        IEnumerator Finale()
        {
            m_frozen = true; // Nothing else happens
            yield return Memory(m_projectors.Length - 1, OllieSays("Mi último cuadro. <wave>Nadie lo vio... hasta hoy.</wave>")); // The last frame
            if (m_rig) m_rig.UseUnscaledTime(true);
            yield return Show(transform.position, BossSays("Eso... <wave>no se puede copiar.</wave>"), 3f, 0.92f, 3.7f); // It understands
            yield return ComeUndone(); // Gone
            StartCoroutine(Lights(1f, m_ambient, 0.8f)); // Back to normal
            if (CinematicDirector.Instance) yield return CinematicDirector.Instance.ReturnToPlayer();
            if (m_rig) { m_rig.StopPerforming(); m_rig.UseUnscaledTime(false); }
            m_act = Act.Over; Music(1f); // The end
            m_boss.Beat(); // Dissolves, drops the tape and the vault opens
        }

        // It breaks into pixels and shrinks until there is nothing left (real time).
        IEnumerator ComeUndone()
        {
            Vector3 size = transform.localScale; // Normal
            for (float t = 0f, next = 0f; t < 1.5f; t += Time.unscaledDeltaTime)
            {
                if (t >= next) { next += 0.4f; BossFx.Burst(transform.position + Vector3.up * 1.6f, 120); if (GameAudio.Instance) GameAudio.Instance.Play(SoundIds.EnemyErased, null, 0.8f, 1f + t * 0.3f); } // Pixels
                transform.localScale = size * Mathf.Lerp(1f, 0.02f, Mathf.SmoothStep(0f, 1f, (t - 0.5f) / 0.9f)); // Smaller
                yield return null;
            }
            transform.localScale = size * 0.02f; // Nothing
        }

        BossProjector Last => m_projectors[m_projectors.Length - 1]; // The one of the end

        // A projector turns on and shows one of her memories.
        IEnumerator Memory(int index, string caption)
        {
            if (index < 0 || index >= m_projectors.Length) yield break; // Missing
            var projector = m_projectors[index];
            var director = CinematicDirector.Instance;
            if (m_lights.Count > 0) StartCoroutine(Lights(0.06f, new Color(0.07f, 0.07f, 0.13f), 0.6f)); // Lights down, like in a cinema
            if (director) yield return director.ShotOf(projector.ScreenPoint, null, 0.01f, 0.72f, -1f, 3.2f); // Camera there
            projector.TurnOn(); // Light
            if (!director) yield break; // No camera
            director.ShowCaption(caption);
            yield return director.Hold(3.6f); // Look at it
            director.HideCaption();
        }

        // The camera looks at the boss while it speaks.
        IEnumerator Look(string caption, float hold)
        {
            if (m_rig) { m_rig.UseUnscaledTime(true); m_rig.Perform(m_rig.CallState, 999f, 1f); } // Pose
            yield return Show(transform.position, caption, hold, 0.92f, 3.7f);
            if (m_rig) { m_rig.StopPerforming(); m_rig.UseUnscaledTime(false); } // Done
        }

        // A camera shot with a caption.
        IEnumerator Show(Vector3 at, string caption, float hold, float distance, float height)
        {
            if (CinematicDirector.Instance) yield return CinematicDirector.Instance.ShotOf(at, caption, hold, distance, -1f, height); // Frame it
        }

        // Back to Ollie and on with the fight.
        IEnumerator Done(float music)
        {
            Music(music);
            if (CinematicDirector.Instance) yield return CinematicDirector.Instance.ReturnToPlayer();
            m_wasBlind = false; m_frozen = false; // Go
        }

        static string BossSays(string text) => $"<color=#{ColorUtility.ToHtmlStringRGB(k_bossColor)}><b>El Reemplazo:</b></color> {text}"; // Who speaks
        static string OllieSays(string text) => $"<color=#{ColorUtility.ToHtmlStringRGB(k_ollieColor)}><b>Ollie:</b></color> {text}"; // Who speaks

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
            foreach (var guard in FindObjectsByType<EnemyAI>()) if (guard != m_boss) guard.Dismiss(); // Door open
            LastFrame.Weapons.WeaponUnlocks.Unlock(LastFrame.Weapons.WeaponId.Corrector); LastFrame.Weapons.WeaponUnlocks.Unlock(LastFrame.Weapons.WeaponId.Pen); // Armed
            var ink = m_ollie.GetComponent<InkAmmo>(); if (ink) ink.SetInk(ink.Max); // Ink
            var body = m_ollie.GetComponent<CharacterController>(); body.enabled = false; m_ollie.transform.position = new Vector3(m_center.x, 0.1f, m_gateZ - 3f); body.enabled = true; // At the door
#endif
        }
    }
}
