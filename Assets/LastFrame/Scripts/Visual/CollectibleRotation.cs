using UnityEngine;

namespace LastFrame.Visual
{
    public class CollectibleRotation : MonoBehaviour
    {
        [Header("Rotation Settings")]
        [SerializeField] float m_rotationSpeed = 25f;

        void Update()
        {
            transform.Rotate(
                Vector3.up,
                m_rotationSpeed * Time.deltaTime,
                Space.World
            );
        }
    }
}