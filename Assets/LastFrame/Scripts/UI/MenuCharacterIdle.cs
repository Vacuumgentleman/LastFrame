
using UnityEngine;

public class MenuCharacterIdle : MonoBehaviour
{
    [Header("Idle Animation")]
    [SerializeField, Range(0f, 0.03f)]
    private float breathingAmount = 0.008f;

    [SerializeField, Min(0.1f)]
    private float breathingDuration = 4f;

    private Vector3 originalScale;

    private void OnEnable()
    {
        originalScale = transform.localScale;
    }

    private void Update()
    {
        float cycle = Time.unscaledTime *
            Mathf.PI * 2f / breathingDuration;

        float breath = (1f - Mathf.Cos(cycle)) * 0.5f;

        transform.localScale = new Vector3(originalScale.x, originalScale.y * (1f + breath * breathingAmount), originalScale.z);
    }

    private void OnDisable()
    {
        transform.localScale = originalScale;
    }
}
