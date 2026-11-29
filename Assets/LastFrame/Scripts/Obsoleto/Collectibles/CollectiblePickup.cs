using UnityEngine;
using LastFrame.UI;

public class CollectiblePickup : MonoBehaviour
{
    public enum CollectibleType
    {
        Film,
        Ink
    }

    [Header("Collectible Settings")]
    [SerializeField] CollectibleType m_type;
    [SerializeField, Min(1)] int m_amount = 1;

    [Header("References")]
    [SerializeField] HUDController m_hud;

    bool m_collected;

    void Awake()
    {
        if (m_hud == null)
            m_hud = FindAnyObjectByType<HUDController>();
    }

    void OnTriggerEnter(Collider other)
    {
        if (m_collected || m_hud == null)
            return;

        if (other.GetComponentInParent<CharacterController>() == null)
            return;

        if (m_hud.IsDead)
            return;

        switch (m_type)
        {
            case CollectibleType.Film:

                m_hud.AddFilm(m_amount);
                Debug.Log("Cinta recolectada");
                break;

            case CollectibleType.Ink:

                if (m_hud.IsAmmoFull)
                    return;

                m_hud.AddAmmo(m_amount);
                Debug.Log("Tinta recolectada");
                break;
        }

        m_collected = true;
        Destroy(gameObject);
    }
}