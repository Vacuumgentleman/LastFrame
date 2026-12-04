using System.Collections;
using LastFrame.Audio;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using LastFrame.Player;
using LastFrame.Core;

namespace LastFrame.UI
{
    [DisallowMultipleComponent]
    public class PauseController : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private GameObject optionsPanel;
        [SerializeField] private GameObject controlsPanel;
        [SerializeField] private GameObject confirmExitPanel;
        [SerializeField] private GameObject pauseCursorEffects;

        [Header("Gameplay References")]
        [SerializeField] private PlayerInputReader playerInput;
        [SerializeField] private PlayerMovement playerMovement;
        [SerializeField] private GameOverSequence gameOver;

        private bool isPaused;
        private bool gameOverStarted;
        private bool isResuming;

        private bool previousInputState;
        private bool previousMovementState;
        private float previousTimeScale;

        public bool IsPaused => isPaused;

        private void Start()
        {
            if (!playerInput)
                playerInput = FindFirstObjectByType<PlayerInputReader>();

            if (!playerMovement)
                playerMovement = FindFirstObjectByType<PlayerMovement>();

            if (!gameOver)
                gameOver = FindFirstObjectByType<GameOverSequence>();

            if (gameOver)
                gameOver.OnGameOverStarted += HandleGameOver;

            HideAllPanels();
            SetCursorEffects(false);
        }

        private void Update()
        {
            if (gameOverStarted || isResuming)
                return;

            bool keyboardPause = Keyboard.current != null &&
            (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.pKey.wasPressedThisFrame); // Esc or P (in browser fullscreen Esc only leaves fullscreen)

            bool gamepadPause = Gamepad.current != null &&
                Gamepad.current.startButton.wasPressedThisFrame;

            if (keyboardPause || gamepadPause)
            {
                if (!isPaused)
                {
                    PauseGame();
                }
                else if (confirmExitPanel && confirmExitPanel.activeSelf)
                {
                    CancelExit();
                }
                else if (controlsPanel && controlsPanel.activeSelf)
                {
                    CloseControls();
                }
                else if (optionsPanel && optionsPanel.activeSelf)
                {
                    CloseOptions();
                }
                else
                {
                    ResumeGame();
                }
            }
        }

        public void PauseGame()
        {
            if (isPaused || gameOverStarted || isResuming)
                return;

            if (!pausePanel || Time.timeScale <= 0f)
                return;

            if (!playerInput || !playerInput.enabled)
                return;

            isPaused = true;
            previousTimeScale = Time.timeScale;

            if (playerInput)
            {
                previousInputState = playerInput.enabled;
                playerInput.enabled = false;
            }

            if (playerMovement)
            {
                previousMovementState = playerMovement.enabled;
                playerMovement.enabled = false;
            }

            Time.timeScale = 0f;

            ShowPanel(pausePanel);
            SetCursorEffects(true);
            PauseMenu.PublishPauseState(true);
        }

        public void ResumeGame()
        {
            if (!isPaused || gameOverStarted || isResuming)
                return;

            StartCoroutine(ResumeRoutine());
        }

        private IEnumerator ResumeRoutine()
        {
            isResuming = true;

            HideAllPanels();
            SetCursorEffects(false);


            yield return null;

            while (Mouse.current != null &&
                   Mouse.current.leftButton.isPressed)
            {
                yield return null;
            }

            yield return null;

            if (gameOverStarted)
            {
                isResuming = false;
                yield break;
            }

            if (playerInput)
                playerInput.enabled = previousInputState;

            if (playerMovement)
                playerMovement.enabled = previousMovementState;

            Time.timeScale = previousTimeScale;

            isPaused = false;
            isResuming = false;
            VolumeSettings.Save();
            PauseMenu.PublishPauseState(false);
        }

        public void OpenOptions()
        {
            if (!isPaused || gameOverStarted ||
                isResuming || !optionsPanel)
                return;

            ShowPanel(optionsPanel);
        }

        public void CloseOptions()
        {
            if (!isPaused || gameOverStarted || isResuming)
                return;

            ShowPanel(pausePanel);
        }

        public void OpenControls()
        {
            if (!isPaused || gameOverStarted ||
                isResuming || !controlsPanel)
                return;

            ShowPanel(controlsPanel);
        }

        public void CloseControls()
        {
            if (!isPaused || gameOverStarted ||
                isResuming || !optionsPanel)
                return;

            ShowPanel(optionsPanel);
        }


        public void OpenExitConfirmation()
        {
            if (!isPaused || gameOverStarted ||
                isResuming || !confirmExitPanel)
                return;

            ShowPanel(confirmExitPanel);
        }


        public void CancelExit()
        {
            if (!isPaused || gameOverStarted || isResuming)
                return;

            ShowPanel(pausePanel);
        }


        private void ShowPanel(GameObject panel)
        {
            if (!panel)
                return;

            HideAllPanels();
            panel.SetActive(true);

            if (EventSystem.current && Gamepad.current != null)
            {
                var first = panel.GetComponentInChildren<Selectable>();
                if (first)
                    EventSystem.current.SetSelectedGameObject(first.gameObject);
            }
        }

        private void HideAllPanels()
        {
            if (pausePanel)
                pausePanel.SetActive(false);

            if (optionsPanel)
                optionsPanel.SetActive(false);

            if (controlsPanel)
                controlsPanel.SetActive(false);

            if (confirmExitPanel)
                confirmExitPanel.SetActive(false);
        }


        public void ReturnToMainMenu()
        {
            if (!isPaused || gameOverStarted || isResuming)
                return;

            if (!confirmExitPanel || !confirmExitPanel.activeSelf)
                return;

            if (!Application.CanStreamedLevelBeLoaded(SetFlow.MainMenu))
            {
                Debug.LogWarning("Main Menu scene is not available.");
                return;
            }

            HideAllPanels();
            SetCursorEffects(false);

            Time.timeScale = 1f;
            isPaused = false;
            VolumeSettings.Save();
            PauseMenu.PublishPauseState(false);

            SetFlow.ResetRun();
            SceneManager.LoadScene(SetFlow.MainMenu);
        }

        private void HandleGameOver()
        {
            gameOverStarted = true;

            StopAllCoroutines();

            HideAllPanels();
            SetCursorEffects(false);

            bool wasPaused = isPaused;
            if (wasPaused)
                Time.timeScale = previousTimeScale;

            isPaused = false;
            isResuming = false;
            if (wasPaused)
            {
                VolumeSettings.Save();
                PauseMenu.PublishPauseState(false);
            }
        }

        private void SetCursorEffects(bool active)
        {
            if (pauseCursorEffects)
                pauseCursorEffects.SetActive(active);
        }

        private void OnDestroy()
        {
            if (gameOver)
                gameOver.OnGameOverStarted -= HandleGameOver;

            if (isPaused)
            {
                if (!gameOverStarted)
                    Time.timeScale = previousTimeScale;
                isPaused = false;
                VolumeSettings.Save();
                PauseMenu.PublishPauseState(false);
            }
        }
    }
}