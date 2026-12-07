using System.Collections.Generic;
using UnityEngine;

namespace Senses2026
{
    public class Updater : MonoBehaviour
    {
        public static Updater Instance
        {
            get
            {
#if UNITY_EDITOR
                if (!Application.isPlaying)
                    return null;
#endif

                if (m_isQuiting)
                    return null;

                if (instance == null)
                {
                    Updater existingInstance;

#if UNITY_6000_0_OR_NEWER

                    // Unity 6+
                    // FindFirstObjectByType is deprecated in newer Unity 6 versions.
                    // We do not care which Updater is found, so FindAnyObjectByType
                    // is the correct and faster replacement.
                    existingInstance = FindAnyObjectByType<Updater>();

#elif UNITY_2022_2_OR_NEWER

                    // Unity 2022.2 - Unity 2023.x
                    existingInstance = FindFirstObjectByType<Updater>();

#else

                    // Older Unity versions
                    existingInstance = FindObjectOfType<Updater>();

#endif

                    if (existingInstance == null)
                    {
                        GameObject obj = new GameObject("- Updater");
                        instance = obj.AddComponent<Updater>();
                        DontDestroyOnLoad(obj);
                    }
                    else
                    {
                        instance = existingInstance;
                    }
                }

                return instance;
            }

            set => instance = value;
        }

        private static Updater instance;

        // ----------------------------------------------
        // Update Queues
        // ----------------------------------------------
        private readonly List<IUpdate> UpdateQueue = new List<IUpdate>();
        private readonly List<IUpdate> UpdateAddQueue = new List<IUpdate>();
        private readonly List<IUpdate> UpdateRemovalQueue = new List<IUpdate>();

        // ----------------------------------------------
        // Load Spreading Settings
        // ----------------------------------------------
        [Header("Load Spreading Settings")]
        public bool m_useLoadSpread = true;

        [Tooltip("How many IUpdate objects to process per frame (only when load spreading is enabled).")]
        public int m_spreadBatchSize = 20;

        private int m_currentSpreadIndex = 0;

        static bool m_isQuiting = false;

        // ----------------------------------------------
        // Registration
        // ----------------------------------------------
        // LastFrame patch (05/12/2026): Stealth registers on every OnEnable (Ollie's crouch toggles it) and unregisters
        // only once on destroy, so copies of a destroyed Ollie stayed in this queue (it survives scene loads). Each frame
        // the update threw on that copy and every Senses after it (guards, cameras) stopped updating: deaf and blind
        // after a death or a set change. Registration is now once per script, and destroyed scripts are skipped and removed.
        public void RegisterUpdate(IUpdate script)
        {
            if (script == null) return;
            if (UpdateRemovalQueue.Remove(script) && UpdateQueue.Contains(script)) return; // Cancelled a pending removal
            if (UpdateQueue.Contains(script) || UpdateAddQueue.Contains(script)) return; // Already registered
            UpdateAddQueue.Add(script);
        }

        public void UnegisterUpdate(IUpdate script)
        {
            UpdateAddQueue.Remove(script);
            UpdateRemovalQueue.Add(script);
        }

        // A Unity object that was destroyed still passes "!= null" through the interface.
        static bool IsDead(IUpdate script) => script == null || (script is Object unityObject && unityObject == null);

        // ----------------------------------------------
        // UNITY
        // ----------------------------------------------
        void Awake()
        {
            Instance = this;
        }

        void Update()
        {
            // --------------------------------------------
            // FAST ADD
            // --------------------------------------------
            if (UpdateAddQueue.Count > 0)
            {
                UpdateQueue.AddRange(UpdateAddQueue);
                UpdateAddQueue.Clear();
            }

            // --------------------------------------------
            // FAST REMOVE
            // --------------------------------------------
            if (UpdateRemovalQueue.Count > 0)
            {
                for (int i = 0; i < UpdateRemovalQueue.Count; i++)
                {
                    UpdateQueue.Remove(UpdateRemovalQueue[i]);
                }

                UpdateRemovalQueue.Clear();
            }

            int count = UpdateQueue.Count;

            if (count == 0)
                return;

            float dt = Time.deltaTime;

            // --------------------------------------------
            // NORMAL UPDATE MODE (NO SPREADING)
            // --------------------------------------------
            if (!m_useLoadSpread)
            {
                for (int i = 0; i < count; i++)
                {
                    IUpdate obj = UpdateQueue[i];

                    if (IsDead(obj)) { UpdateRemovalQueue.Add(obj); continue; } // LastFrame: drop destroyed scripts
                    obj.PerformUpdate(dt);
                }

                return;
            }

            // --------------------------------------------
            // LOAD-SPREADING MODE
            // --------------------------------------------
            int batchCount = Mathf.Min(m_spreadBatchSize, count);

            for (int i = 0; i < batchCount; i++)
            {
                if (m_currentSpreadIndex >= count)
                    m_currentSpreadIndex = 0;

                IUpdate target = UpdateQueue[m_currentSpreadIndex];
                m_currentSpreadIndex++; // LastFrame: advance first, so one failing script cannot freeze the ones after it

                if (IsDead(target)) { UpdateRemovalQueue.Add(target); continue; } // LastFrame: drop destroyed scripts
                target.PerformUpdate(dt);
            }
        }

        void OnApplicationQuit()
        {
            m_isQuiting = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetQuitFlag()
        {
            m_isQuiting = false;
        }
    }
}