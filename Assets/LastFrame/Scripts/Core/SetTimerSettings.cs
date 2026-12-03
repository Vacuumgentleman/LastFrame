using System; // Serializable
using UnityEngine; // ScriptableObject

namespace LastFrame.Core // Shared scripts of Last Frame
{
    /// <summary>
    /// Time limit of each set (team decision 1/12: sets 2-4 with 3 minutes, set 1 and set 5 without limit; tune by hand after playtests).
    /// One asset in a Resources folder ("SO_SetTimerSettings"), so the timer finds it in any set without being placed in the scenes.
    /// </summary>
    [CreateAssetMenu(fileName = "SO_SetTimerSettings", menuName = "Last Frame/Set Timer Settings")]
    public class SetTimerSettings : ScriptableObject // Time limits per set
    {
        public const string ResourceName = "SO_SetTimerSettings"; // Resources.Load name

        [Serializable]
        public class SetLimit // Limit of one set
        {
            public string Scene = ""; // Scene name, e.g. 11_Set2_Props
            [Min(0)] public float Seconds = 180f; // 0 = no limit
        }

        [Tooltip("Sets that are not listed have no time limit.")]
        public SetLimit[] Limits = // Defaults (team decision 1/12)
        {
            new SetLimit { Scene = "10_Set1_Tutorial", Seconds = 0f }, // Tutorial: no limit
            new SetLimit { Scene = "11_Set2_Props", Seconds = 180f }, // 3 minutes
            new SetLimit { Scene = "12_Set3_Iluminado", Seconds = 180f }, // 3 minutes
            new SetLimit { Scene = "13_Set4_Camaras", Seconds = 180f }, // 3 minutes
            new SetLimit { Scene = "14_Set5_Reemplazo", Seconds = 0f }, // Boss fight: no limit
        };
        [Tooltip("Seconds left when the clock turns red and blinks.")]
        [Min(0)] public float WarningSeconds = 60f; // Last minute
        [Tooltip("Blinks per second during the warning.")]
        [Min(0.1f)] public float BlinkRate = 2f; // Blink speed

        /// <summary>Seconds allowed in the given scene (0 = no limit).</summary>
        public float SecondsFor(string sceneName)
        {
            foreach (var limit in Limits) if (limit != null && limit.Scene == sceneName) return limit.Seconds; // Listed
            return 0f; // Not listed: no limit
        }
    }
}
