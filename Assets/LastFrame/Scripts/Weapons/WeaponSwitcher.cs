using System; // Action delegate for events
using LastFrame.Player; // PlayerInputReader
using UnityEngine; // MonoBehaviour

namespace LastFrame.Weapons // Weapon scripts of Last Frame
{
    /// <summary>
    /// Switches between the weapons Ollie has found with Q and sends left click to the active weapon.
    /// Tutorial (05/12): set 1 starts unarmed; a weapon becomes usable when WeaponUnlocks says so, and is equipped right away.
    /// </summary>
    [DisallowMultipleComponent] // One switcher per player
    [RequireComponent(typeof(PlayerInputReader))] // Reads attack and switch input
    public class WeaponSwitcher : MonoBehaviour // Weapon selection
    {
        [Tooltip("Weapons in switch order. The first unlocked one is equipped at start.")]
        [SerializeField] Weapon[] m_weapons; // Pen and corrector

        PlayerInputReader m_input; // Cached input reader
        int m_index = -1; // Active weapon index

        public Weapon Current => m_index >= 0 ? m_weapons[m_index] : null; // Active weapon or null (unarmed)
        public bool IsArmed => Current; // True once a weapon is in her hands

        public event Action<Weapon> OnWeaponChanged; // For HUD and placeholder label
        /// <summary>She pressed attack with no weapon yet (tutorial hint).</summary>
        public event Action OnUnarmedAttack; // Hint "find a weapon"

        // Caches input and finds weapons if the list is empty.
        void Awake()
        {
            m_input = GetComponent<PlayerInputReader>(); // Required component
            if (m_weapons == null || m_weapons.Length == 0) m_weapons = GetComponentsInChildren<Weapon>(); // Auto-fill list
        }

        void OnEnable() => WeaponUnlocks.OnUnlocked += HandleUnlocked; // Equip new finds
        void OnDisable() => WeaponUnlocks.OnUnlocked -= HandleUnlocked;

        // Equips the first unlocked weapon (none in the tutorial).
        void Start()
        {
            for (int i = 0; i < m_weapons.Length; i++) m_weapons[i].SetEquipped(false); // Start with all off
            for (int i = 0; i < m_weapons.Length; i++) if (WeaponUnlocks.IsUnlocked(m_weapons[i].Id)) { Equip(i); break; } // First found weapon
        }

        // Handles switch and attack input every frame.
        void Update()
        {
            if (m_weapons.Length == 0 || LastFrame.Core.GameplayLock.IsLocked) return; // Nothing to use, or a cinematic is playing
            if (m_input.SwitchWeaponPressedThisFrame) EquipNextUnlocked(); // Q = next found weapon
            if (!m_input.AttackPressedThisFrame) return; // No click
            if (Current) Current.TryAttack(); // Left click = attack
            else OnUnarmedAttack?.Invoke(); // Nothing in her hands yet
        }

        /// <summary>Activates the weapon at an index and deactivates the previous one. Locked weapons are ignored.</summary>
        public void Equip(int index)
        {
            if (index == m_index || index < 0 || index >= m_weapons.Length) return; // Invalid or same weapon
            if (!WeaponUnlocks.IsUnlocked(m_weapons[index].Id)) return; // Not found yet
            if (Current) Current.SetEquipped(false); // Put away old weapon
            m_index = index; // Store new index
            Current.SetEquipped(true); // Take out new weapon
            OnWeaponChanged?.Invoke(Current); // Notify HUD / label
        }

        // Next unlocked weapon after the current one.
        void EquipNextUnlocked()
        {
            for (int step = 1; step <= m_weapons.Length; step++) // Every other weapon once
            {
                int i = ((m_index < 0 ? -1 : m_index) + step) % m_weapons.Length; // Wrap around
                if (i < 0) i += m_weapons.Length; // Safety
                if (WeaponUnlocks.IsUnlocked(m_weapons[i].Id)) { Equip(i); return; } // Found one
            }
        }

        // A weapon was just found: take it out.
        void HandleUnlocked(WeaponId id)
        {
            for (int i = 0; i < m_weapons.Length; i++) if (m_weapons[i].Id == id) { Equip(i); return; } // Equip the new one
        }
    }
}
