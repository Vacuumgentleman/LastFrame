
using System.Collections;
using TMPro;
using UnityEngine;

public class MenuIntroController : MonoBehaviour
{
    [Header("Scene References")]
    [SerializeField] private RectTransform menuViewport;
    [SerializeField] private RectTransform tvScreen;
    [SerializeField] private TMP_Text countdownText;
    [SerializeField] private GameObject countdownSweep;
    [SerializeField] private GameObject tvStatic;
    [SerializeField] private CanvasGroup menuButtons;

    [Header("Cursor")]
    [SerializeField] private GameObject menuCursor;
    [SerializeField] private GameObject cursorEffects;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip beepSound;

    [Header("Intro Settings")]
    [SerializeField] private float initialZoom = 13f;
    [SerializeField] private float countdownInterval = 1f;
    [SerializeField] private float zoomDuration = 1.8f;

    private static bool introPlayed;
    private float skipHeld; // Seconds Space has been held (05/12: hold Space to skip)
    private bool introRunning; // True while the countdown and zoom play

    private Vector2 originalPosition;
    private Vector3 originalScale;

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        introPlayed = false;
    }

    private void Start()
    {
        Canvas.ForceUpdateCanvases();

        originalPosition = menuViewport.anchoredPosition;
        originalScale = menuViewport.localScale;

        if (introPlayed)
        {
            FinishIntro();
            return;
        }

        introRunning = true;
        StartCoroutine(PlayIntro());
    }

    // Hold Space to skip the countdown and the zoom.
    private void Update()
    {
        if (!introRunning) return;
        var k = UnityEngine.InputSystem.Keyboard.current;
        skipHeld = k != null && k.spaceKey.isPressed ? skipHeld + Time.unscaledDeltaTime : 0f;
        if (skipHeld < 0.6f) return;
        StopAllCoroutines();
        introRunning = false;
        if (audioSource) audioSource.Stop();
        countdownText.gameObject.SetActive(false);
        if (countdownSweep != null) countdownSweep.SetActive(false);
        menuViewport.localScale = originalScale;
        menuViewport.anchoredPosition = originalPosition;
        FinishIntro();
    }

    private IEnumerator PlayIntro()
    {
        SetInteraction(false);

        if (tvStatic != null)
            tvStatic.SetActive(false);

        countdownText.gameObject.SetActive(true);
        countdownText.text = "3";

        if (countdownSweep != null)
            countdownSweep.SetActive(true);

        // Calcular el centro de la pantalla del TV.
        Vector3 screenCenter = tvScreen.TransformPoint(
            tvScreen.rect.center
        );

        Vector3 localCenter =
            menuViewport.InverseTransformPoint(screenCenter);

        // Ampliar y centrar el televisor.
        menuViewport.localScale =
            originalScale * initialZoom;

        RectTransform parent =
            menuViewport.parent as RectTransform;

        Vector3 targetCenter = parent.TransformPoint(
            parent.rect.center
        );

        Vector3 currentCenter =
            menuViewport.TransformPoint(localCenter);

        menuViewport.position += targetCenter - currentCenter;

        Vector2 zoomedPosition =
            menuViewport.anchoredPosition;

        Vector3 zoomedScale =
            menuViewport.localScale;

        // Reproducir los tres pitidos desde el inicio.
        if (audioSource != null && beepSound != null)
            audioSource.PlayOneShot(beepSound);

        // Cuenta regresiva sincronizada.
        for (int number = 3; number >= 1; number--)
        {
            countdownText.text = number.ToString();

            yield return new WaitForSecondsRealtime(
                countdownInterval
            );
        }

        countdownText.gameObject.SetActive(false);

        if (countdownSweep != null)
            countdownSweep.SetActive(false);

        // Alejamiento cinematográfico.
        float elapsed = 0f;

        while (elapsed < zoomDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(
                elapsed / zoomDuration
            );

            float smooth = Mathf.SmoothStep(0f, 1f, t);

            menuViewport.localScale = Vector3.Lerp(
                zoomedScale,
                originalScale,
                smooth
            );

            menuViewport.anchoredPosition = Vector2.Lerp(
                zoomedPosition,
                originalPosition,
                smooth
            );

            yield return null;
        }

        introPlayed = true;

        FinishIntro();

        if (countdownSweep != null)
            countdownSweep.SetActive(false);
    }

    private void FinishIntro()
    {
        introRunning = false; // Done (played or skipped)
        introPlayed = true; // Not again this session
        menuViewport.localScale = originalScale;
        menuViewport.anchoredPosition = originalPosition;

        countdownText.gameObject.SetActive(false);

        if (tvStatic != null)
            tvStatic.SetActive(true);

        SetInteraction(true);
    }

    private void SetInteraction(bool enabled)
    {
        if (menuButtons != null)
        {
            menuButtons.interactable = enabled;
            menuButtons.blocksRaycasts = enabled;
        }

        if (menuCursor != null)
            menuCursor.SetActive(enabled);

        if (cursorEffects != null)
            cursorEffects.SetActive(enabled);

        Cursor.visible = enabled;
    }
}
