using LastFrame.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

namespace LastFrame.UI
{
    public class MainMenuController : MonoBehaviour
    {
        private const string PrologueScene = "02_Prologue";

        [Header("Menu Panels")]
        [SerializeField] private GameObject exitPanel;
        [SerializeField] private GameObject optionsPanel;
        [SerializeField] private GameObject controlsPanel;
        [SerializeField] private GameObject creditsPanel;

        [Header("Testing")]
        [SerializeField] private bool simulateWebGL;

        private bool m_leaving;

        private void Awake()
        {
            CloseExitPanel();
            CloseOptionsPanel();
            CloseCreditsPanel();
            SetPanelActive(controlsPanel, false);
        }

       
        private void Update()
        {
            if (m_leaving || Keyboard.current == null)
                return;

            if (!Keyboard.current.escapeKey.wasPressedThisFrame)
                return;

            if (IsPanelOpen(exitPanel))
            {
                CloseExitPanel();
            }
            else if (IsPanelOpen(controlsPanel))
            {
                CloseControlsPanel();
            }
            else if (IsPanelOpen(optionsPanel))
            {
                CloseOptionsPanel();
            }
            else if (IsPanelOpen(creditsPanel))
            {
                CloseCreditsPanel();
            }
        }

        public void Play()
        {
            if (m_leaving) return;

            string nextScene =
                Application.CanStreamedLevelBeLoaded(PrologueScene)
                ? PrologueScene
                : SetFlow.FirstSet;

            if (!Application.CanStreamedLevelBeLoaded(nextScene))
            {
                Debug.LogError("No se encuentra la escena de inicio.");
                return;
            }

            m_leaving = true;

            SetFlow.ResetRun();

            SceneManager.LoadScene(nextScene);
        }

        public void Quit()
        {
            if (Application.platform == RuntimePlatform.WebGLPlayer
                || (Application.isEditor && simulateWebGL))
            {
                OpenExitPanel();
                return;
            }

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // EXIT PANEL

        public void OpenExitPanel()
        {
            SetPanelActive(exitPanel, true);
        }

        public void CloseExitPanel()
        {
            SetPanelActive(exitPanel, false);
        }

        // OPTIONS PANEL

        public void OpenOptionsPanel()
        {
            SetPanelActive(exitPanel, false);
            SetPanelActive(controlsPanel, false);
            SetPanelActive(creditsPanel, false);
            SetPanelActive(optionsPanel, true);
        }

        public void CloseOptionsPanel()
        {
            SetPanelActive(optionsPanel, false);
        }

        // CONTROLS PANEL

        public void OpenControlsPanel()
        {
            SetPanelActive(optionsPanel, false);
            SetPanelActive(controlsPanel, true);
        }

        public void CloseControlsPanel()
        {
            SetPanelActive(controlsPanel, false);
            SetPanelActive(optionsPanel, true);
        }

        // CREDITS PANEL

        public void OpenCreditsPanel()
        {
            SetPanelActive(exitPanel, false);
            SetPanelActive(optionsPanel, false);
            SetPanelActive(controlsPanel, false);
            SetPanelActive(creditsPanel, true);
        }

        public void CloseCreditsPanel()
        {
            SetPanelActive(creditsPanel, false);
        }

        

        private void SetPanelActive(GameObject panel, bool active)
        {
            if (panel != null)
                panel.SetActive(active);
        }

        private bool IsPanelOpen(GameObject panel)
        {
            return panel != null && panel.activeInHierarchy;
        }
    }
}