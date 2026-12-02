using TMPro; // TextMeshProUGUI
using UnityEngine; // GameObject, RectTransform, Color
using UnityEngine.EventSystems; // EventSystem (buttons)
using UnityEngine.InputSystem; // Keyboard, Mouse, Gamepad
using UnityEngine.InputSystem.UI; // InputSystemUIInputModule
using UnityEngine.UI; // Canvas, CanvasScaler, Image, Button

namespace LastFrame.UI // UI scripts of Last Frame
{
    /// <summary>
    /// Small helpers shared by the placeholder screens (splash, menu, prologue, ending) that are built by code
    /// until Laura's and Oscar's real screens exist. Keeps every placeholder with the same look and input.
    /// </summary>
    public static class PlaceholderUI // Code-built UI helpers
    {
        public static readonly Color Paper = new Color(0.95f, 0.93f, 0.88f); // Text (paper white)
        public static readonly Color Mustard = new Color(0.86f, 0.66f, 0.18f); // GDD: Play button in mustard
        public static readonly Color Ink = new Color(0.08f, 0.07f, 0.1f); // Background (ink black)

        /// <summary>Full-screen overlay canvas with a solid background, parented to the given object.</summary>
        public static Transform NewCanvas(Transform owner, Color background, int sortingOrder = 100)
        {
            var root = new GameObject("PlaceholderUI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)); // Own canvas
            root.transform.SetParent(owner, false); // Tidy hierarchy
            var canvas = root.GetComponent<Canvas>(); // Canvas
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; // Full screen
            canvas.sortingOrder = sortingOrder; // On top
            var scaler = root.GetComponent<CanvasScaler>(); // Resolution independence
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; // Scale with screen
            scaler.referenceResolution = new Vector2(1920, 1080); // Reference size
            NewRect("Background", root.transform, Vector2.zero, Vector2.one).gameObject.AddComponent<Image>().color = background; // Solid background
            return root.transform; // Parent for the rest
        }

        /// <summary>Centered TextMeshPro label stretched between two anchors.</summary>
        public static TextMeshProUGUI NewText(string name, Transform parent, Vector2 min, Vector2 max, float size, Color color, string text = "")
        {
            var label = NewRect(name, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>(); // Label
            label.alignment = TextAlignmentOptions.Center; // Centered
            label.fontSize = size; // Size
            label.color = color; // Color
            label.raycastTarget = false; // No clicks
            label.text = text; // Content
            return label; // Ready
        }

        /// <summary>Button with a colored plate and a centered label.</summary>
        public static Button NewButton(string name, Transform parent, Vector2 min, Vector2 max, string text, Color plate, Color textColor)
        {
            var rect = NewRect(name, parent, min, max); // Button area
            var image = rect.gameObject.AddComponent<Image>(); // Plate
            image.color = plate; // Color
            var button = rect.gameObject.AddComponent<Button>(); // Clickable
            button.targetGraphic = image; // Highlight the plate
            NewText("Label", rect, Vector2.zero, Vector2.one, 44, textColor, text).fontStyle = FontStyles.Bold; // Label
            return button; // Ready
        }

        /// <summary>Creates an EventSystem with the Input System module if the scene has none (needed for buttons).</summary>
        public static void EnsureEventSystem()
        {
            if (Object.FindFirstObjectByType<EventSystem>()) return; // Already there
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule)); // New Input System UI
        }

        /// <summary>Stretched RectTransform between two anchors.</summary>
        public static RectTransform NewRect(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform)); // UI object
            var rt = (RectTransform)go.transform; // Its rect
            rt.SetParent(parent, false); // Under the parent
            rt.anchorMin = min; rt.anchorMax = max; // Anchors
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; // Fill the anchors
            return rt; // Ready
        }

        /// <summary>True when any key, the left mouse button or the gamepad south button was pressed this frame.</summary>
        public static bool AnyPressed()
        {
            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) return true; // Keyboard
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true; // Click
            return Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame; // Gamepad
        }
    }
}
