using LastFrame.Collectibles;
using UnityEngine;

namespace LastFrame.UI
{
    /// <summary>
    /// Bridges Daniel's memory tape (MemoryTape, the pickup that opens the set exit) with Laura's HUD film counter:
    /// when the tape of this set is picked up, the HUD adds one film.
    /// </summary>
    public class TapeCounterHUD : MonoBehaviour
    {
        [SerializeField] HUDController m_hud;

        void Awake()
        {
            if (m_hud == null) m_hud = FindAnyObjectByType<HUDController>();
        }

        void OnEnable() => MemoryTape.OnTapeCollected += OnTape;
        void OnDisable() => MemoryTape.OnTapeCollected -= OnTape;

        void OnTape(MemoryTape _tape)
        {
            if (m_hud != null) m_hud.AddFilm(1);
        }
    }
}
