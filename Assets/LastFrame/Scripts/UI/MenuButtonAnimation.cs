
using UnityEngine;
using UnityEngine.EventSystems;

public class MenuButtonAnimation : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler,
    IPointerDownHandler,
    IPointerUpHandler
{
    [Header("Animation Settings")]
    [SerializeField] private float hoverScale = 1.13f;
    [SerializeField] private float pressedScale = 0.90f;
    [SerializeField] private float animationDuration = 0.15f;

    private Vector3 originalScale;
    private Vector3 targetScale;
    private Vector3 velocity;
    private bool isHovered;

    private void Awake()
    {
        originalScale = transform.localScale;
        targetScale = originalScale;
    }

    private void Update()
    {
        transform.localScale = Vector3.SmoothDamp(
            transform.localScale,
            targetScale,
            ref velocity,
            animationDuration,
            Mathf.Infinity,
            Time.unscaledDeltaTime
        );
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovered = true;
        targetScale = originalScale * hoverScale;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
        targetScale = originalScale;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        targetScale = originalScale * pressedScale;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        targetScale = isHovered
            ? originalScale * hoverScale
            : originalScale;
    }

    private void OnDisable()
    {
        isHovered = false;
        velocity = Vector3.zero;
        targetScale = originalScale;
        transform.localScale = originalScale;
    }
}
