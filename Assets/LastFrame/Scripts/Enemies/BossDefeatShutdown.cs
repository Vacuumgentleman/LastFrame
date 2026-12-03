using UnityEngine; // MonoBehaviour, Object

namespace LastFrame.Enemies // Enemy scripts of Last Frame
{
    /// <summary>
    /// When El Reemplazo is defeated the set calms down (issue #12, team decision 1/12): every other guard dissolves
    /// and every security camera turns off for good, so Ollie can pick up the last tape and walk out through the vault door.
    /// Lives on the boss next to BossReplacement and only listens to its OnDefeated event.
    /// </summary>
    [RequireComponent(typeof(BossReplacement))] // Needs the boss events
    public class BossDefeatShutdown : MonoBehaviour // Set shutdown after the boss
    {
        [SerializeField] bool m_dismissGuards = true; // Dissolve the other enemies
        [SerializeField] bool m_shutDownCameras = true; // Turn off the security cameras

        BossReplacement m_boss; // Who we listen to

        // Hooks the defeat event.
        void Awake()
        {
            m_boss = GetComponent<BossReplacement>(); // Same object
            m_boss.OnDefeated += HandleDefeated; // Listen
        }

        // Unhooks the event.
        void OnDestroy()
        {
            if (m_boss) m_boss.OnDefeated -= HandleDefeated; // Stop listening
        }

        // Dissolves the guards and turns the cameras off.
        void HandleDefeated()
        {
            int guards = 0, cameras = 0; // Counts for the log
            if (m_dismissGuards)
                foreach (var enemy in FindObjectsByType<EnemyAI>(FindObjectsSortMode.None)) // Every enemy in the set
                    if (enemy != m_boss && enemy.State != EnemyState.Dead) { enemy.Dismiss(); guards++; } // Same dissolve as a hit
            if (m_shutDownCameras)
                foreach (var cam in FindObjectsByType<CameraInkBlind>(FindObjectsSortMode.None)) { cam.ShutDown(); cameras++; } // Off for good
            Debug.Log($"[BossDefeatShutdown] set calmed down: {guards} guards dissolved, {cameras} cameras off", this); // Console
        }
    }
}
