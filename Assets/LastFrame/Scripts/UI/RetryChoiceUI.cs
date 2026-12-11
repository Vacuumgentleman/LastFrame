using System.Collections.Generic; // List
using TMPro; // TMP_Text
using UnityEngine; // MonoBehaviour, RectTransform
using UnityEngine.EventSystems; // EventSystem (keyboard and gamepad selection)
using UnityEngine.UI; // Button, Navigation

namespace LastFrame.UI // UI scripts of Last Frame
{
    /// <summary>
    /// "Reintentar / Salir" over the game over frame, so a death does not always end the whole run.
    /// Reuses editable buttons placed in PF_GameOverPanel / PF_ResultsPanel when present, preserving their Edit Mode layout;
    /// otherwise clones the pause "exit" buttons from the HUD at runtime as fallback.
    /// GameOverSequence waits for Decided; SetFlow counts the retries.
    /// </summary>
    public class RetryChoiceUI : MonoBehaviour // Retry or leave
    {
        const string k_retryTemplate = "Btn_CancelExit"; // Golden button of the HUD
        const string k_leaveTemplate = "Btn_ConfirmExit"; // Wine button of the HUD
        const float k_inputDelay = 0.8f; // Seconds without input: avoids choosing with the click that was held when she died
        const float k_buttonY = 200f; // Fallback pixels from the bottom (above the hint)
        const float k_buttonX = 230f; // Fallback pixels from the center

        float m_readyAt; // Unscaled time when the buttons start to work
        readonly List<GameObject> m_spawned = new List<GameObject>(); // Runtime fallback buttons to destroy on Clear
        readonly List<GameObject> m_reused = new List<GameObject>(); // Edit Mode prefab buttons to hide on Clear

        /// <summary>True once the player chose.</summary>
        public bool Decided { get; private set; } // GameOverSequence waits for it
        /// <summary>True = try the set again. False = leave.</summary>
        public bool WantsRetry { get; private set; } // The choice

        // Hides pre-placed Edit Mode choice buttons until RetryChoiceUI activates them.
        public static void HideButtons(Transform host)
        {
            if (!host) return; // Nothing to hide
            string[] names = { "Btn_Retry", "Btn_Leave", "Btn_RetrySet", "Btn_Continue" }; // Pre-placed button names
            foreach (string name in names) // Each button
            {
                var child = host.Find(name); // Direct child on panel/card
                if (child) child.gameObject.SetActive(false); // Hidden until shown
            }
        }

        // Adds or activates the two buttons on the game over panel; returns null if neither prefab buttons nor HUD templates exist.
        public static RetryChoiceUI Show(GameOverUI panel, int retriesLeft)
        {
            Button existingRetry = FindChildButton(panel.transform, "Btn_Retry"); // Editable retry button
            Button existingLeave = FindChildButton(panel.transform, "Btn_Leave"); // Editable leave button
            Button retryTemplate = existingRetry ? null : FindButton(panel, k_retryTemplate); // Fallback look of "Reintentar"
            Button leaveTemplate = existingLeave ? null : FindButton(panel, k_leaveTemplate); // Fallback look of "Salir"
            if ((!existingRetry && !retryTemplate) || (!existingLeave && !leaveTemplate)) return null; // Not the official HUD

            var choice = panel.gameObject.AddComponent<RetryChoiceUI>(); // Lives on the panel
            choice.m_readyAt = Time.unscaledTime + k_inputDelay; // Short wait
            panel.SetHint(retriesLeft == 1 ? "Te queda <color=#F2C14E>1 reintento</color> en este set" : $"Te quedan <color=#F2C14E>{retriesLeft} reintentos</color> en este set"); // Footer

            Button retry = choice.BindOrCreate(existingRetry, retryTemplate, "Btn_Retry", "Reintentar", -k_buttonX, k_buttonY, true); // Left
            Button leave = choice.BindOrCreate(existingLeave, leaveTemplate, "Btn_Leave", "Salir", k_buttonX, k_buttonY, false); // Right
            retry.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = leave, selectOnRight = leave }; // Arrows / stick
            leave.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = retry, selectOnRight = retry }; // Arrows / stick
            Cursor.visible = true; // The mouse is needed here
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(retry.gameObject); // Enter or the gamepad button retries
            return choice; // Wait for it
        }

        // Shows "Reintentar (N) / Continuar" on the results card, reusing editable prefab buttons when present.
        public static RetryChoiceUI ShowOn(RectTransform host, int retriesLeft, float y)
        {
            bool canRetry = retriesLeft > 0; // Any left
            Button existingRetry = FindChildButton(host, "Btn_RetrySet"); // Editable retry button
            Button existingGo = FindChildButton(host, "Btn_Continue"); // Editable continue button
            Button retryTemplate = existingRetry ? null : FindButton(host, k_leaveTemplate); // Fallback wine button
            Button goTemplate = existingGo ? null : FindButton(host, k_retryTemplate); // Fallback gold button
            if ((!existingRetry && !retryTemplate) || (!existingGo && !goTemplate)) return null; // Not the official HUD

            var choice = host.gameObject.AddComponent<RetryChoiceUI>(); // Lives on the card
            choice.m_readyAt = Time.unscaledTime + k_inputDelay; // Short wait
            Button retry = choice.BindOrCreate(existingRetry, retryTemplate, "Btn_RetrySet", canRetry ? $"Reintentar ({retriesLeft})" : "Sin reintentos", -k_buttonX, y, true); // Left
            Button go = choice.BindOrCreate(existingGo, goTemplate, "Btn_Continue", "Continuar", k_buttonX, y, false); // Right
            retry.interactable = canRetry; // Greyed out without retries
            retry.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = go, selectOnRight = go }; // Arrows / stick
            go.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = canRetry ? retry : go, selectOnRight = canRetry ? retry : go }; // Arrows / stick
            Cursor.visible = true; // The mouse is needed here
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(go.gameObject); // Enter or the gamepad button continues
            return choice; // Wait for it
        }

        // Hides prefab buttons and destroys fallback runtime buttons (the results panel is reused).
        public void Clear()
        {
            foreach (var go in m_reused) if (go) go.SetActive(false); // Keep prefab buttons for next set
            foreach (var go in m_spawned) if (go) Destroy(go); // Clean up runtime fallback copies
            Destroy(this); // And the brain
        }

        // Finds a pre-placed editable button directly under the panel or card.
        static Button FindChildButton(Transform host, string name)
        {
            var child = host ? host.Find(name) : null; // Direct child
            return child ? child.GetComponent<Button>() : null; // Button component
        }

        // Finds a HUD button by name, also inside hidden panels.
        static Button FindButton(Component panel, string name)
        {
            Canvas canvas = panel.GetComponentInParent<Canvas>(true); // HUD
            if (!canvas) return null; // Not in a HUD
            foreach (Button b in canvas.rootCanvas.GetComponentsInChildren<Button>(true)) if (b.name == name) return b; // Match
            return null; // Not found
        }

        // Reuses an editable prefab button as-is, or clones the template at (x, y) as fallback.
        Button BindOrCreate(Button existing, Button template, string objectName, string label, float x, float y, bool retry)
        {
            Button button; // Target button
            if (existing) // Placed in Edit Mode: keep its RectTransform untouched
            {
                button = existing; // Reuse prefab button
                m_reused.Add(button.gameObject); // Hide on Clear instead of destroying
            }
            else // Fallback: clone from HUD pause panel
            {
                button = Instantiate(template, transform); // Same art and hover animation
                button.name = objectName; // Readable hierarchy
                var rt = (RectTransform)button.transform; // Its rect
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f); // Bottom center
                rt.anchoredPosition = new Vector2(x, y); // Side by side
                rt.SetAsLastSibling(); // Over the drawing
                m_spawned.Add(button.gameObject); // Destroy on Clear
            }

            button.onClick = new Button.ButtonClickedEvent(); // Fresh click listener
            button.onClick.AddListener(() => Choose(retry)); // Its own action
            button.interactable = true; // Active by default
            var text = button.GetComponentInChildren<TMP_Text>(true); // Its label
            if (text) text.text = label; // Updated text
            button.gameObject.SetActive(true); // Visible
            return button; // Ready
        }

        // A button was pressed: remembers the choice once.
        void Choose(bool retry)
        {
            if (Decided || Time.unscaledTime < m_readyAt) return; // Already chosen, or too soon
            WantsRetry = retry; // The choice
            Decided = true; // GameOverSequence goes on
        }
    }
}
