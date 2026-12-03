using System; // Serializable
using System.Collections.Generic; // Dictionary
using UnityEngine; // ScriptableObject, AudioClip
using UnityEngine.Audio; // AudioMixer, AudioMixerGroup

namespace LastFrame.Audio // Sound of Last Frame
{
    /// <summary>
    /// Every sound and music track of the game in one asset (Audio/Resources/SoundLibrary).
    /// GameAudio plays sounds by id; to replace a placeholder, drop the new clip(s) into its entry: no code changes.
    /// Several clips in one entry = random variation (footsteps, props). The ids are listed in GameAudio (SoundIds).
    /// </summary>
    [CreateAssetMenu(menuName = "Last Frame/Audio/Sound Library", fileName = "SoundLibrary")] // One per project
    public class SoundLibrary : ScriptableObject // Sound table
    {
        [Serializable] // Edited in the Inspector
        public class Sound // One game sound
        {
            public string id; // Name GameAudio asks for (e.g. "ollie.step.wood")
            public AudioClip[] clips; // One is picked at random each time
            [Range(0f, 1f)] public float volume = 0.8f; // Base volume
            [Range(0f, 0.5f)] public float pitchJitter = 0.06f; // Random pitch +- (less repetitive)
            [Tooltip("0 = same volume everywhere (Ollie, UI). 1 = fades with distance from Ollie and pans left/right (enemies, props).")]
            [Range(0f, 1f)] public float spatial = 0f; // Distance fade and pan
            [TextArea(1, 3)] public string note; // What it is and whether it is a placeholder
        }

        [Header("Efectos")]
        public Sound[] sounds = Array.Empty<Sound>(); // All effects

        [Header("Música (bucles)")]
        public AudioClip musicMenu; // Menus, prologue, results, credits
        public AudioClip musicStealth; // Sets while nobody chases her
        public AudioClip musicChase; // Layer that fades in while an enemy chases her
        public AudioClip musicBoss; // Set with El Reemplazo
        [Range(0f, 1f)] public float musicVolume = 0.45f; // Music level

        [Header("Ambiente (bucle)")]
        public AudioClip ambienceStudio; // Room tone of the studio sets
        [Range(0f, 1f)] public float ambienceVolume = 0.25f; // Ambience level

        [Header("Mezclador (volumen en opciones y pausa)")]
        [Tooltip("AM_LastFrame (Audio/Mixers). Empty = volumes are multiplied in code as before.")]
        public AudioMixer mixer; // Master -> Music, SFX with exposed volumes
        public AudioMixerGroup musicGroup; // Music and the chase layer
        public AudioMixerGroup sfxGroup; // Effects, UI clicks and the studio ambience

        Dictionary<string, Sound> m_map; // id -> sound (built on first use)

        /// <summary>The entry for an id, or null when it does not exist or has no clips.</summary>
        public Sound Get(string id)
        {
            if (m_map == null) // First call: index the table
            {
                m_map = new Dictionary<string, Sound>();
                foreach (var s in sounds) if (s != null && !string.IsNullOrEmpty(s.id)) m_map[s.id] = s;
            }
            return m_map.TryGetValue(id, out var sound) && sound.clips != null && sound.clips.Length > 0 ? sound : null;
        }

        void OnValidate() => m_map = null; // Re-index after edits in the Inspector
    }
}
