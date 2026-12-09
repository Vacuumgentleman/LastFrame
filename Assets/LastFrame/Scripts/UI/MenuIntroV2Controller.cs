
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class MenuIntroV2Controller : MonoBehaviour
{
    [Header("Scene References")]
    [SerializeField] private CanvasGroup introFade;
    [SerializeField] private CanvasGroup menuButtons;
    [SerializeField] private CanvasGroup gameLogo;

    [Header("Cursor")]
    [SerializeField] private GameObject menuCursor;
    [SerializeField] private GameObject cursorEffects;

    [Header("Intro Settings")]
    [SerializeField] private float fadeDuration = 1.5f;

    private static bool introPlayed;
    private bool introRunning;
    private float skipHeld;

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        introPlayed = false;
    }

    private void Start()
    {
        if (introPlayed || introFade == null)
        {
            FinishIntro();
            return;
        }

        StartCoroutine(PlayIntro());
    }

    private void Update()
    {
        if (!introRunning) return;

        var keyboard = Keyboard.current;

        skipHeld = keyboard != null &&
                   keyboard.spaceKey.isPressed
            ? skipHeld + Time.unscaledDeltaTime
            : 0f;

        if (skipHeld >= 0.6f)
        {
            StopAllCoroutines();
            FinishIntro();
        }
    }

    private IEnumerator PlayIntro()
    {
        introRunning = true;

        SetInteraction(false);

        if (gameLogo != null)
        {
            gameLogo.alpha = 0f;
            gameLogo.transform.localScale = Vector3.one * 0.96f;
        }

        introFade.alpha = 1f;
        introFade.blocksRaycasts = true;
        introFade.gameObject.SetActive(true);

        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.033f);

            float t = Mathf.Clamp01(
                elapsed / fadeDuration
            );

            introFade.alpha = 1f - t;

            if (gameLogo != null)
            {
                float logoT = Mathf.InverseLerp(0.2f, 0.9f, t);
                float smoothLogo = Mathf.SmoothStep(0f, 1f, logoT);

                gameLogo.alpha = smoothLogo;

                gameLogo.transform.localScale = Vector3.one *
                    Mathf.Lerp(0.96f, 1f, smoothLogo);
            }

            yield return null;
        }

        FinishIntro();
    }

    private void FinishIntro()
    {
        introRunning = false;
        introPlayed = true;

        if (introFade != null)
        {
            introFade.alpha = 0f;
            introFade.blocksRaycasts = false;
            introFade.gameObject.SetActive(false);
        }


        if (gameLogo != null)
        {
            gameLogo.alpha = 1f;
            gameLogo.transform.localScale = Vector3.one;
        }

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
