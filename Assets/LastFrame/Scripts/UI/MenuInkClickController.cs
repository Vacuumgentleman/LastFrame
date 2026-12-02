using UnityEngine;
using UnityEngine.InputSystem;

public class MenuInkClickController : MonoBehaviour
{
    [SerializeField] private RectTransform effectsContainer;
    [SerializeField] private GameObject inkSplashPrefab;

    private Canvas canvas;

    private void Awake()
    {
        canvas = effectsContainer.GetComponentInParent<Canvas>();
    }

    private void Update()
    {
        if (Mouse.current == null)
            return;

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            SpawnInkSplash();
        }
    }

    private void SpawnInkSplash()
    {
        Vector2 mousePosition = Mouse.current.position.ReadValue();

        Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : canvas.worldCamera;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            effectsContainer,
            mousePosition,
            uiCamera,
            out Vector2 localPosition))
        {
            GameObject splash = Instantiate(
                inkSplashPrefab,
                effectsContainer
            );

            RectTransform splashRect =
                splash.GetComponent<RectTransform>();

            splashRect.anchoredPosition = localPosition;
        }
    }
}