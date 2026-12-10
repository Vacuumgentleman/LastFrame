using TMPro; // TMP_Text
using UnityEngine; // MonoBehaviour, RectTransform
using UnityEngine.EventSystems; // EventSystem (keyboard and gamepad selection)
using UnityEngine.UI; // Button, Navigation

namespace LastFrame.UI // UI scripts of Last Frame
{
    /// <summary>
    /// "Reintentar / Salir" over the game over frame, so a death does not always end the whole run.
    /// The buttons are copies of the ones in the pause "exit" panel of the HUD, made at runtime: no scene or prefab is edited.
    /// GameOverSequence waits for Decided; SetFlow counts the retries.
    /// </summary>
    public class RetryChoiceUI : MonoBehaviour // Retry or leave
    {
        const string k_retryTemplate = "Btn_CancelExit"; // Golden button of the HUD
        const string k_leaveTemplate = "Btn_ConfirmExit"; // Wine button of the HUD
        const float k_inputDelay = 0.8f; // Seconds without input: avoids choosing with the click that was held when she died
        const float k_buttonY = 200f; // Pixels from the bottom (above the hint)
        const float k_buttonX = 230f; // Pixels from the center

        float m_readyAt; // Unscaled time when the buttons start to work

        /// <summary>True once the player chose.</summary>
        public bool Decided { get; private set; } // GameOverSequence waits for it
        /// <summary>True = try the set again. False = leave.</summary>
        public bool WantsRetry { get; private set; } // The choice

        /// <summary>Adds the two buttons to the game over panel. Returns null if the HUD buttons are not found (then the old flow plays).</summary>
        public static RetryChoiceUI Show(GameOverUI panel, int retriesLeft)
        {
            Button retryTemplate = FindButton(panel, k_retryTemplate); // Look of "Reintentar"
            Button leaveTemplate = FindButton(panel, k_leaveTemplate); // Look of "Salir"
            if (!retryTemplate || !leaveTemplate) return null; // Not the official HUD

            var choice = panel.gameObject.AddComponent<RetryChoiceUI>(); // Lives on the panel
            choice.m_readyAt = Time.unscaledTime + k_inputDelay; // Short wait
            panel.SetHint(retriesLeft == 1 ? "Te queda <color=#F2C14E>1 reintento</color> en este set" : $"Te quedan <color=#F2C14E>{retriesLeft} reintentos</color> en este set"); // Footer

            Button retry = choice.NewButton(retryTemplate, "Btn_Retry", "Reintentar", -k_buttonX, true); // Left
            Button leave = choice.NewButton(leaveTemplate, "Btn_Leave", "Salir", k_buttonX, false); // Right
            retry.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = leave, selectOnRight = leave }; // Arrows / stick
            leave.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = retry, selectOnRight = retry }; // Arrows / stick
            Cursor.visible = true; // The mouse is needed here
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(retry.gameObject); // Enter or the gamepad button retries
            return choice; // Wait for it
        }

        /// <summary>09/12: "Reintentar / Continuar" at the bottom of the results of a finished set. Continue is picked by default.
        /// Without retries left the retry button is greyed out. 10/12: the retry button shows how many are left, "Reintentar (2)".
        /// Returns null if the HUD buttons are not found.</summary>
        public static RetryChoiceUI ShowOn(RectTransform host, int retriesLeft, float y)
        {
            bool canRetry = retriesLeft > 0; // Any left
            Button retryTemplate = FindButton(host, k_leaveTemplate); // Wine: retrying costs something
            Button goTemplate = FindButton(host, k_retryTemplate); // Gold: the way forward
            if (!retryTemplate || !goTemplate) return null; // Not the official HUD
            var choice = host.gameObject.AddComponent<RetryChoiceUI>(); // Lives on the card
            choice.m_readyAt = Time.unscaledTime + k_inputDelay; // Short wait
            Button retry = choice.NewButton(retryTemplate, "Btn_RetrySet", canRetry ? $"Reintentar ({retriesLeft})" : "Sin reintentos", -k_buttonX, true); // Left
            Button go = choice.NewButton(goTemplate, "Btn_Continue", "Continuar", k_buttonX, false); // Right
            ((RectTransform)retry.transform).anchoredPosition = new Vector2(-k_buttonX, y); ((RectTransform)go.transform).anchoredPosition = new Vector2(k_buttonX, y); // On the card
            retry.interactable = canRetry; // Greyed out without retries
            retry.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = go, selectOnRight = go }; // Arrows / stick
            go.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = canRetry ? retry : go, selectOnRight = canRetry ? retry : go }; // Arrows / stick
            Cursor.visible = true; // The mouse is needed here
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(go.gameObject); // Enter or the gamepad button continues
            return choice; // Wait for it
        }

        /// <summary>Removes the buttons (the results panel is reused).</summary>
        public void Clear()
        {
            foreach (Transform child in transform) if (child.name == "Btn_RetrySet" || child.name == "Btn_Continue") Destroy(child.gameObject); // Buttons
            Destroy(this); // And the brain
        }

        // Finds a HUD button by name, also inside hidden panels.
        static Button FindButton(Component panel, string name)
        {
            Canvas canvas = panel.GetComponentInParent<Canvas>(true); // HUD
            if (!canvas) return null; // Not in a HUD
            foreach (Button b in canvas.rootCanvas.GetComponentsInChildren<Button>(true)) if (b.name == name) return b; // Match
            return null; // Not found
        }

        // Copies a button, places it at the bottom of the panel and gives it a new text and action.
        Button NewButton(Button template, string objectName, string label, float x, bool retry)
        {
            Button button = Instantiate(template, transform); // Same art and hover animation
            button.name = objectName; // Readable hierarchy
            button.onClick = new Button.ButtonClickedEvent(); // Forget the action of the pause panel
            button.onClick.AddListener(() => Choose(retry)); // Its own action
            var rt = (RectTransform)button.transform; // Its rect
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f); // Bottom center
            rt.anchoredPosition = new Vector2(x, k_buttonY); // Side by side
            rt.SetAsLastSibling(); // Over the drawing
            var text = button.GetComponentInChildren<TMP_Text>(true); // Its label
            if (text) text.text = label; // New text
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
