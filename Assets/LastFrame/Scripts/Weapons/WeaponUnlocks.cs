using System; // Action delegate for events
using System.Collections.Generic; // HashSet
using LastFrame.Core; // SetFlow (which scene is a set)
using UnityEngine; // RuntimeInitializeOnLoadMethod
using UnityEngine.SceneManagement; // sceneLoaded

namespace LastFrame.Weapons // Weapon scripts of Last Frame
{
    /// <summary>Ollie's two weapons.</summary>
    public enum WeaponId { Pen, Corrector } // Ink pen (ranged) and corrector (melee)

    /// <summary>
    /// Which weapons Ollie has found in this run (tutorial, 05/12).
    /// Set 1 starts with none: the corrector and the pen are picked up in the tutorial. The unlocks survive the scene loads.
    /// Starting a later set from the editor (nothing unlocked yet) gives both, so every set can be tested on its own.
    /// </summary>
    public static class WeaponUnlocks // Run state of the weapons
    {
        static readonly HashSet<WeaponId> s_unlocked = new HashSet<WeaponId>(); // Found weapons

        /// <summary>A weapon was found (switcher equips it, tutorial, feedback).</summary>
        public static event Action<WeaponId> OnUnlocked; // New weapon

        /// <summary>True if Ollie can use this weapon.</summary>
        public static bool IsUnlocked(WeaponId id) => s_unlocked.Contains(id); // Lookup

        /// <summary>True if Ollie has at least one weapon.</summary>
        public static bool HasAny => s_unlocked.Count > 0; // Armed?

        /// <summary>Gives Ollie a weapon. Does nothing if she already has it.</summary>
        public static void Unlock(WeaponId id)
        {
            if (s_unlocked.Add(id)) OnUnlocked?.Invoke(id); // Only the first time
        }

        /// <summary>Forgets every weapon (new run).</summary>
        public static void ResetRun() => s_unlocked.Clear(); // Unarmed

        // Hooks the scene loads when the game starts (also without domain reload).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            s_unlocked.Clear(); // Clean state
            OnUnlocked = null; // No stale listeners from the last play session
            SceneManager.sceneLoaded -= OnSceneLoaded; // Avoid double hooks
            SceneManager.sceneLoaded += OnSceneLoaded; // Decide the weapons of each set
        }

        // Set 1 always starts unarmed; any other set started directly gets both weapons.
        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return; // Additive loads do not count
            if (scene.name == SetFlow.FirstSet) { ResetRun(); return; } // Tutorial: nothing yet
            if (SetFlow.IsSet(scene.name) && !HasAny) { Unlock(WeaponId.Corrector); Unlock(WeaponId.Pen); } // Test start in a later set
        }
    }
}
