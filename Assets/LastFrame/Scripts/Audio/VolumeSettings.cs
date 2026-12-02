using System; // Action, Enum
using UnityEngine; // PlayerPrefs, Mathf, Debug
using UnityEngine.Audio; // AudioMixer

namespace LastFrame.Audio // Sound of Last Frame
{
    /// <summary>The three volume channels the options and pause menus control.</summary>
    public enum VolumeChannel { Master, Music, Sfx } // Master = everything; Sfx also carries the studio ambience

    /// <summary>
    /// Saved player volumes (0-1) for Master, Music and SFX, applied to the AudioMixer AM_LastFrame.
    /// GameAudio binds the mixer when the game starts; every VolumeSlider reads and writes here, so the
    /// main menu and the pause menu always show the same values. Sliders are linear (0-1); the mixer gets decibels.
    /// Without a mixer (not assigned in the SoundLibrary) GameAudio falls back to multiplying the volumes in code.
    /// </summary>
    public static class VolumeSettings // Player volume options
    {
        public const string MasterParam = "MasterVolume", MusicParam = "MusicVolume", SfxParam = "SFXVolume"; // Exposed parameters of AM_LastFrame
        const string MasterKey = "LastFrame.MasterVolume", MusicKey = "LastFrame.MusicVolume", SfxKey = "LastFrame.SfxVolume"; // PlayerPrefs keys (Music and SFX keep GameAudio's original keys)
        const float SilenceDb = -80f; // Lowest value of a mixer fader

        static AudioMixer s_mixer; // The game's mixer (null until GameAudio binds it)
        static bool s_warned; // Missing exposed parameter already reported

        /// <summary>Raised when a volume changes (channel, new value 0-1). Keeps sliders of the same channel in sync.</summary>
        public static event Action<VolumeChannel, float> OnChanged;

        /// <summary>True when the mixer is bound and the volumes are applied there.</summary>
        public static bool HasMixer => s_mixer; // Unity null check

        // Stores the mixer and applies the saved volumes to it.
        /// <summary>Gives the game's mixer (GameAudio does it on Start) and applies the saved volumes.</summary>
        public static void Bind(AudioMixer mixer)
        {
            s_mixer = mixer; // Null keeps the code fallback
            ApplyAll(); // Saved values into the mixer
        }

        // Reads a channel from PlayerPrefs.
        /// <summary>Saved volume of a channel, 0-1 (1 the first time the game runs).</summary>
        public static float Get(VolumeChannel channel) => PlayerPrefs.GetFloat(Key(channel), 1f); // Full volume by default

        // Saves, applies and announces a new value.
        /// <summary>Changes a channel's volume: saves it, applies it to the mixer and tells the sliders.</summary>
        public static void Set(VolumeChannel channel, float value)
        {
            value = Mathf.Clamp01(value); // Slider range
            PlayerPrefs.SetFloat(Key(channel), value); // Remembered between sessions
            Apply(channel, value); // Heard at once
            OnChanged?.Invoke(channel, value); // Other sliders follow
        }

        // Writes PlayerPrefs to disk (in WebGL, to the browser's storage).
        /// <summary>Writes the saved volumes to disk. Sliders call it when released or closed (WebGL does not save on its own).</summary>
        public static void Save() => PlayerPrefs.Save(); // Flush

        // Pushes every saved channel into the mixer.
        /// <summary>Applies all saved volumes to the mixer.</summary>
        public static void ApplyAll()
        {
            foreach (VolumeChannel channel in Enum.GetValues(typeof(VolumeChannel))) Apply(channel, Get(channel)); // Master, Music, Sfx
        }

        // Gain to multiply in code when there is no mixer (1 when the mixer does the work).
        /// <summary>Volume factor for code-side mixing: Master x channel without a mixer, 1 with one (avoids lowering twice).</summary>
        public static float FallbackGain(VolumeChannel channel) => HasMixer ? 1f : Get(VolumeChannel.Master) * Get(channel); // Old behaviour as a safety net

        // Converts a 0-1 slider value to mixer decibels.
        /// <summary>Linear 0-1 to decibels: 1 = 0 dB, 0.5 = -6 dB, 0 = silence (-80 dB).</summary>
        public static float ToDecibels(float linear) => linear <= 0.0001f ? SilenceDb : Mathf.Max(SilenceDb, Mathf.Log10(linear) * 20f); // Perceptual curve

        // Sets one exposed parameter of the mixer.
        static void Apply(VolumeChannel channel, float value)
        {
            if (!s_mixer) return; // Fallback mode: GameAudio multiplies
            if (s_mixer.SetFloat(Param(channel), ToDecibels(value)) || s_warned) return; // Applied (or already warned)
            s_warned = true; // Only once
            Debug.LogWarning($"[VolumeSettings] The mixer {s_mixer.name} has no exposed parameter '{Param(channel)}'. Expose the group volumes as {MasterParam}, {MusicParam} and {SfxParam}."); // Setup hint
        }

        // PlayerPrefs key of a channel.
        static string Key(VolumeChannel channel) => channel == VolumeChannel.Master ? MasterKey : channel == VolumeChannel.Music ? MusicKey : SfxKey; // One key per channel

        // Exposed mixer parameter of a channel.
        static string Param(VolumeChannel channel) => channel == VolumeChannel.Master ? MasterParam : channel == VolumeChannel.Music ? MusicParam : SfxParam; // One parameter per channel
    }
}
