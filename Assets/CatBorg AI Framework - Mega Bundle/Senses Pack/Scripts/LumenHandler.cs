using System.Collections.Generic;

namespace Senses2026
{
    public sealed class LumenHandler
    {
        private static volatile LumenHandler instance;
        private static object syncRoot = new System.Object();
        public static LumenHandler Instance
        {
            get
            {
                if (instance == null)
                {
                    lock (syncRoot)
                    {
                        if (instance == null)
                            instance = new LumenHandler();
                    }
                }

                return instance;
            }
        }

        List<Stealth> m_lumen_StealthAddons = new List<Stealth>();
        LightDetector m_lightDetector;
        int m_currentIndex;
        int m_nextIndex;
        bool m_wasEnabled = false;

        // LastFrame patch (05/12/2026): this handler outlives scene loads, but the light detector it created lives in the
        // scene. After a death or a set change it still said "enabled" with a destroyed detector, so light was never
        // measured again; and Ollie's Stealth was added once per crouch, leaving destroyed copies ("Stealth has been destroyed").
        public bool WasEnabled => m_wasEnabled && m_lightDetector != null;
        public void Enable(LightDetector _lightDetector)
        {
            m_lightDetector = _lightDetector;
            m_wasEnabled = true;
        }
        public void Register(Stealth _stealth)
        {
            if (_stealth == null || m_lumen_StealthAddons.Contains(_stealth)) return; // Once per Stealth
            m_lumen_StealthAddons.Add(_stealth);
        }
        public void Remove(Stealth _stealth)
        {
            m_lumen_StealthAddons.Remove(_stealth);
        }


        public Stealth GetNext_Stealth()
        {
            m_lumen_StealthAddons.RemoveAll(s => s == null); // Destroyed with their scene
            if (m_lumen_StealthAddons.Count == 0) return null;
            m_currentIndex = m_nextIndex;
            m_nextIndex++;
            if (m_nextIndex > m_lumen_StealthAddons.Count - 1) m_nextIndex = 0;
            if (m_currentIndex > m_lumen_StealthAddons.Count - 1) m_currentIndex = 0;

            return m_lumen_StealthAddons[m_currentIndex];
        }
    }
}