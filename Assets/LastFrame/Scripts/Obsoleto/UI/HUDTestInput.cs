using UnityEngine;
using UnityEngine.InputSystem;

namespace LastFrame.UI
{
    /// <summary>
    /// TEMPORARY: drives the HUD from the keyboard until the real combat/health systems exist.
    /// Q = melee (starts the cooldown), Left click = ink shot (uses ammo), H = take a hit,
    /// R = refill ammo, N = next level. Remove this component once gameplay calls HUDController directly.
    /// </summary>
    public class HUDTestInput : MonoBehaviour
    {
        [SerializeField] HUDController m_hud;

        void Awake()
        {
            if (m_hud == null)
                m_hud = FindAnyObjectByType<HUDController>();

            if (m_hud != null)
                m_hud.OnDeath += () =>
                    Debug.Log("[HUD] Game Over");
        }

        void Update()
        {
            if (m_hud == null || m_hud.IsDead) return;

            Keyboard _kb = Keyboard.current;
            Mouse _mouse = Mouse.current;

            // Cambiar de arma
            if (_kb != null && _kb.qKey.wasPressedThisFrame)
            {
                m_hud.SwitchWeapon();
            }

            // Atacar con el arma equipada
            if (_mouse != null &&
                _mouse.leftButton.wasPressedThisFrame)
            {
                if (m_hud.CurrentWeapon ==
                    HUDController.WeaponType.Corrector)
                {
                    m_hud.TryUseMelee();
                }
                else
                {
                    m_hud.TryUseAmmo();
                }
            }

            // Prueba de daño
            if (_kb != null && _kb.hKey.wasPressedThisFrame)
                m_hud.TakeHit();

            // Prueba de recuperación de munición
            if (_kb != null && _kb.rKey.wasPressedThisFrame)
                m_hud.AddAmmo(1);

            // Prueba de avance de nivel
            if (_kb != null && _kb.nKey.wasPressedThisFrame)
                m_hud.NextLevel();
        }
    }
}
