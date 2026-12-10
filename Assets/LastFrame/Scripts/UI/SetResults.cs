using System.Collections; // Coroutine
using LastFrame.Core; // SetFlow, GameOverSequence
using UnityEngine; // Time
using UnityEngine.SceneManagement; // Scene name

namespace LastFrame.UI // UI scripts of Last Frame
{
    /// <summary>
    /// 09/12: when Ollie leaves a set through its door, the game stops and shows how stealthy she was (like the mission results of a stealth game):
    /// time, times seen, enemies erased and hearts lost come in one by one, then a rank from S to D. The time is shown but does not count yet.
    /// "Continuar" goes to the next set; "Reintentar" plays the set again and spends one of its 2 retries (SetFlow).
    /// Uses Laura's results panel of the HUD (ResultsUI); without it the door works as before.
    /// </summary>
    public static class SetResults // Results of a finished set
    {
        /// <summary>What the player chose.</summary>
        public class Choice { public bool Retry; } // Filled when it ends

        const int k_seenPoints = 2; // Each time an enemy saw her
        const int k_erasedPoints = 1; // Each enemy erased
        const int k_heartPoints = 1; // Each heart lost
        static readonly int[] k_rankLimits = { 0, 2, 4, 7 }; // Most points for S, A, B, C (more = D)
        static readonly string[] k_ranks = { "S", "A", "B", "C", "D" }; // Best to worst
        static readonly string[] k_rankLines = { "Fantasma del estudio", "Casi invisible", "Buena toma", "Te vieron demasiado", "Escándalo en el set" }; // Under the stamp

        /// <summary>Rank for these numbers (also for tests).</summary>
        public static string Rank(int seen, int erased, int heartsLost, bool erasedCounts, out string line)
        {
            int points = seen * k_seenPoints + (erasedCounts ? erased * k_erasedPoints : 0) + heartsLost * k_heartPoints; // Penalty
            int i = 0; while (i < k_rankLimits.Length && points > k_rankLimits[i]) i++; // First limit it fits in
            line = k_rankLines[i]; // Short comment
            return k_ranks[i]; // Letter
        }

        /// <summary>Shows the results and waits for the choice. Does nothing if the set has no results panel.</summary>
        public static IEnumerator Play(Choice choice)
        {
            var panel = Object.FindFirstObjectByType<ResultsUI>(FindObjectsInactive.Include); // Laura's panel in the HUD
            var stats = Object.FindAnyObjectByType<GameOverSequence>(); // What happened in the set
            if (!panel || !stats) yield break; // Old flow
            string scene = SceneManager.GetActiveScene().name; // This set
            bool erasedCounts = scene != SetFlow.FirstSet && scene != SetFlow.LastSet; // The tutorial teaches to erase, and the boss gate asks for every guard
            string rank = Rank(stats.TimesDetected, stats.EnemiesErased, stats.HeartsLost, erasedCounts, out string line); // S..D
            float timeScale = Time.timeScale; Time.timeScale = 0f; // Nobody moves while the results are on
            var show = panel.PlaySet(Title(scene), stats.TimeInSet, stats.TimesDetected, stats.EnemiesErased, stats.HeartsLost, erasedCounts, rank, line); // One by one
            while (show.MoveNext()) { Time.timeScale = 0f; yield return show.Current; } // A cinematic that ends now must not wake the set up
            int left = SetFlow.RetriesLeft; // Retries of this set
            panel.SetHint(left > 0 ? $"Te {(left == 1 ? "queda" : "quedan")} <color=#F2C14E>{left}</color> {(left == 1 ? "reintento" : "reintentos")} en este set" : "Ya no te quedan reintentos en este set", 178f); // GDD: 2 per set (retrying spends one)
            var buttons = RetryChoiceUI.ShowOn(panel.Card, left > 0, 110f); // Under the hint
            if (buttons) { while (!buttons.Decided) { Time.timeScale = 0f; yield return null; } choice.Retry = buttons.WantsRetry && left > 0; buttons.Clear(); } // Waits (time scale 0)
            else { while (!AnyKey()) { Time.timeScale = 0f; yield return null; } } // No HUD buttons: any key continues
            panel.SetHint("", 120f); // Back where the game over expects it
            panel.Hide(); // Gone
            Time.timeScale = timeScale > 0f ? timeScale : 1f; // Back before loading
        }

        // "SET 2 SUPERADO" from the scene name (11_Set2_Props).
        static string Title(string scene)
        {
            int at = scene.IndexOf("Set"); // "Set2"
            string number = at >= 0 && at + 3 < scene.Length ? scene.Substring(at + 3, 1) : ""; // "2"
            return string.IsNullOrEmpty(number) ? "SET SUPERADO" : $"SET {number} SUPERADO"; // Title
        }

        // Fallback when there are no buttons.
        static bool AnyKey() => UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.anyKey.wasPressedThisFrame;
    }
}
