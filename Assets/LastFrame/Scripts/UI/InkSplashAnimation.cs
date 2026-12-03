using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class InkSplashAnimation : MonoBehaviour
{
    [SerializeField] private float duration = 0.5f;
    [SerializeField] private float startScale = 0.5f;
    [SerializeField] private float endScale = 1.5f;

    private Image splashImage;
    private float elapsedTime;

    private void Awake()
    {
        splashImage = GetComponent<Image>();

        transform.localScale = Vector3.one * startScale;

        transform.localRotation = Quaternion.Euler(
            0, 0, Random.Range(-180f, 180f)
        );

        splashImage.raycastTarget = false;
    }

    private void Update()
    {
        elapsedTime += Time.unscaledDeltaTime;

        float progress = Mathf.Clamp01(elapsedTime / duration);

        float scale = Mathf.Lerp(startScale, endScale, progress);
        transform.localScale = Vector3.one * scale;

        Color color = splashImage.color;
        color.a = 1f - progress;
        splashImage.color = color;

        if (progress >= 1f)
        {
            Destroy(gameObject);
        }
    }
}