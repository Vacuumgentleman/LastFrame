using UnityEngine;

public class CollectibleVisual : MonoBehaviour
{
    [Header("Rotation")]
    [SerializeField] float m_rotationSpeed = 45f;

    [Header("Floating")]
    [SerializeField] float m_floatAmplitude = 0.15f;
    [SerializeField] float m_floatFrequency = 0.8f;

    Vector3 m_initialPosition;

    void Awake()
    {
        m_initialPosition = transform.localPosition;
    }

    void Update()
    {
        transform.Rotate(
            Vector3.up,
            m_rotationSpeed * Time.deltaTime,
            Space.Self
        );

        float offset = Mathf.Sin(
            Time.time * m_floatFrequency * Mathf.PI * 2f
        ) * m_floatAmplitude;

        transform.localPosition =
            m_initialPosition + Vector3.up * offset;
    }
}