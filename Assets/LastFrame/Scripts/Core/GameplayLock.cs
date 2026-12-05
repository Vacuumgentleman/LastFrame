using UnityEngine; // RuntimeInitializeOnLoadMethod

namespace LastFrame.Core // Core systems of Last Frame
{
    /// <summary>
    /// True while a cinematic (splash, camera shot, tutorial) owns the screen (05/12).
    /// Pickups, the exit door and the weapons ignore input while it is locked, so E or a click during a shot does nothing.
    /// </summary>
    public static class GameplayLock // Global input lock
    {
        /// <summary>A cinematic is playing: gameplay input is ignored.</summary>
        public static bool IsLocked { get; set; } // Set by the CinematicDirector

        // Domain reload off: start unlocked on every Play.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            IsLocked = false; // Clean state
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= Unlock; // No double hook
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += Unlock; // Every new scene starts unlocked
        }

        static void Unlock(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => IsLocked = false;
    }
}
