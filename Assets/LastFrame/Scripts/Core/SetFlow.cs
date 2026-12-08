using System.Collections.Generic; // List
using LastFrame.Collectibles; // MemoryTape (tape counter)
using LastFrame.Player; // InkAmmo (ink kept between sets)
using LastFrame.UI; // HUDController (film counter x/5)
using UnityEngine; // Application, Random, Object
using UnityEngine.SceneManagement; // SceneManager

namespace LastFrame.Core // Shared scripts of Last Frame
{
    /// <summary>
    /// Order of the sets and what Ollie keeps between them (issue #10, first step of the GameManager #5).
    /// Fixed order (team decision 05/12): 1 tutorial -> 2 -> 3 -> 4 -> 5 boss. The old random order of sets 2-4 stays behind k_randomMiddleSets.
    /// Ink is kept from set to set (GDD) and the tapes count for the HUD film counter (x/5).
    /// Static on purpose: it must survive scene loads. When the GameManager (#5) exists it can call these methods.
    /// </summary>
    public static class SetFlow // Run order between sets
    {
        public const string FirstSet = "10_Set1_Tutorial"; // Tutorial
        public const string LastSet = "14_Set5_Reemplazo"; // The Replacement
        static readonly string[] k_middleSets = { "11_Set2_Props", "12_Set3_Iluminado", "13_Set4_Camaras" }; // Played in this order
        static readonly bool k_randomMiddleSets = false; // True = old GDD shuffle of sets 2-4 (kept, not deleted)
        static readonly string[] k_afterLastSet = { "21_Ending", "22_Results", "01_MainMenu" }; // First one in Build Settings wins
        public const string MainMenu = "01_MainMenu"; // Game over goes back here (GDD)
        /// <summary>PROPOSAL (Daniel, 08/12): times Ollie may retry the same set before the game over. 0 = old GDD rule (every death ends the run).</summary>
        public static readonly int RetriesPerSet = 2; // Two retries = three tries per set

        static List<string> s_order; // Order of this run (null until needed)
        static int s_carriedInk = -1; // Ink when leaving the last set (-1 = nothing to carry)
        static string s_currentSet; // Set being played (null = none yet)
        static int s_retriesUsed; // Retries spent in the current set
        static int s_tapesAtSetStart; // Tapes she had when she entered the current set

        /// <summary>Tapes picked up in this run (HUD x/5).</summary>
        public static int TapesCollected { get; private set; } // Run total
        /// <summary>Tapes of the run that just ended (the ending screen reads it after the run is reset).</summary>
        public static int LastRunTapes { get; private set; } // Kept after ResetRun
        /// <summary>Order of this run, or empty if it has not been decided yet.</summary>
        public static IReadOnlyList<string> Order => s_order ?? (IReadOnlyList<string>)new string[0]; // Debug / results

        // Hooks the scene loads and the tape event when the game starts (also with "Enter Play Mode" without domain reload).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            ResetRun(); // Clean state
            SceneManager.sceneLoaded -= OnSceneLoaded; // Avoid double hooks
            SceneManager.sceneLoaded += OnSceneLoaded; // Restore ink and tapes in each set
            MemoryTape.OnTapeCollected -= OnTape; // Avoid double hooks
            MemoryTape.OnTapeCollected += OnTape; // Count tapes
        }

        /// <summary>Forgets the run (game over, back to the menu or a new game).</summary>
        public static void ResetRun()
        {
            s_order = null; // New random order next time
            s_carriedInk = -1; // Nothing to carry
            TapesCollected = 0; // No tapes
            s_currentSet = null; // The next set starts with all its retries
            s_retriesUsed = 0; // None spent
            s_tapesAtSetStart = 0; // No tapes
        }

        /// <summary>True if the scene is one of the 5 sets.</summary>
        public static bool IsSet(string sceneName) => sceneName == FirstSet || sceneName == LastSet || System.Array.IndexOf(k_middleSets, sceneName) >= 0; // Set check

        /// <summary>Retries left in the set being played (0 outside the sets).</summary>
        public static int RetriesLeft => IsSet(SceneManager.GetActiveScene().name) ? Mathf.Max(0, RetriesPerSet - s_retriesUsed) : 0; // For the game over

        /// <summary>Spends a retry and restarts the set as Ollie entered it: same ink, full hearts, and the tape of this try is lost.</summary>
        public static void RetrySet()
        {
            string set = SceneManager.GetActiveScene().name; // This set
            s_currentSet = set; // Same set: the count is not reset on load
            s_retriesUsed++; // One less
            TapesCollected = s_tapesAtSetStart; // The tape has to be found again
            Debug.Log($"[SetFlow] Retry {s_retriesUsed}/{RetriesPerSet} of {set} (tapes {TapesCollected}, ink {s_carriedInk})"); // Debug
            SceneManager.LoadScene(set); // The ink is given back in OnSceneLoaded
        }

        /// <summary>Name of the scene after this one (builds the random order the first time).</summary>
        public static string NextSceneFrom(string current)
        {
            if (s_order == null || !s_order.Contains(current)) BuildOrder(current); // First door of the run, or started from another set
            int i = s_order.IndexOf(current); // Where we are
            if (i < 0) return s_order[0]; // Door in a test scene: start the run at set 1
            if (i >= 0 && i + 1 < s_order.Count) return s_order[i + 1]; // Next set
            foreach (string scene in k_afterLastSet) if (Application.CanStreamedLevelBeLoaded(scene)) return scene; // After set 5: ending, results or menu
            return MainMenu; // Last resort
        }

        /// <summary>Saves what Ollie keeps and loads the next set (called by the set exit door).</summary>
        public static void LoadNextSet()
        {
            string current = SceneManager.GetActiveScene().name; // This set
            LoadScene(NextSceneFrom(current)); // Where to go
        }

        /// <summary>Saves what Ollie keeps and loads the given scene (a door with a fixed destination, tests).</summary>
        public static void LoadScene(string next)
        {
            string current = SceneManager.GetActiveScene().name; // This scene
            var ink = Object.FindFirstObjectByType<InkAmmo>(); // Ollie's ink
            s_carriedInk = ink ? ink.Current : -1; // Keep it for the next set
            if (!IsSet(next)) { LastRunTapes = TapesCollected; ResetRun(); } // Leaving the run (ending / menu): keep the tape count for the ending, start clean next time
            Debug.Log($"[SetFlow] {current} -> {next} (tapes {TapesCollected}, ink {s_carriedInk})"); // Debug
            SceneManager.LoadScene(next); // Go
        }

        // Run order: set 1, then sets 2-4 (fixed, or shuffled if k_randomMiddleSets), then set 5. If the game started in a middle set (editor), that set goes first.
        static void BuildOrder(string current)
        {
            var middle = new List<string>(k_middleSets); // Sets to shuffle
            s_order = new List<string>(); // New run
            if (current == FirstSet || !IsSet(current)) s_order.Add(FirstSet); // Normal start
            else if (middle.Remove(current)) s_order.Add(current); // Started in a middle set from the editor
            if (k_randomMiddleSets) for (int i = middle.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (middle[i], middle[j]) = (middle[j], middle[i]); } // Fisher-Yates shuffle
            if (current != LastSet) s_order.AddRange(middle); // Middle sets
            s_order.Add(LastSet); // Always last
            Debug.Log("[SetFlow] Run order: " + string.Join(" -> ", s_order)); // Debug
        }

        // Counts a tape for the whole run.
        static void OnTape(MemoryTape tape) => TapesCollected++; // +1 (the HUD adds it on its own through TapeCounterHUD)

        // A set was loaded: give back the ink and show the tapes of the previous sets.
        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single || !IsSet(scene.name)) return; // Only the sets
            if (scene.name != s_currentSet) { s_currentSet = scene.name; s_retriesUsed = 0; s_tapesAtSetStart = TapesCollected; } // New set: all its retries
            if (s_carriedInk >= 0) { var ink = Object.FindFirstObjectByType<InkAmmo>(); if (ink) ink.SetInk(s_carriedInk); } // Ink kept (GDD)
            if (TapesCollected > 0) { var hud = Object.FindFirstObjectByType<HUDController>(); if (hud) hud.AddFilm(TapesCollected); } // HUD starts at 0 in every scene
        }
    }
}
