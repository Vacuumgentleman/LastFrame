using System; // Action delegate for events
using LastFrame.Weapons; // WeaponUnlocks, WeaponId
using UnityEngine; // GameObject

namespace LastFrame.Collectibles // Pickups of Last Frame
{
    /// <summary>
    /// A weapon lying in the set (tutorial, 05/12). Ollie starts set 1 unarmed: picking this up with E unlocks
    /// the corrector or the pen for the rest of the run and equips it. The tutorial plays its camera shot from OnAnyWeaponPicked.
    /// </summary>
    public class WeaponPickup : Collectible // Weapon unlock
    {
        [Header("Weapon")]
        [SerializeField] WeaponId m_weapon = WeaponId.Corrector; // What it unlocks

        /// <summary>Any weapon pickup was collected (tutorial camera shot, splash).</summary>
        public static event Action<WeaponPickup> OnAnyWeaponPicked; // Tutorial

        public WeaponId Weapon => m_weapon; // Read-only id

        // Already found (e.g. a later set started from the editor): the pickup is not needed.
        // Start, not Awake: WeaponUnlocks decides the weapons of the set on sceneLoaded, which runs after Awake.
        void Start()
        {
            if (WeaponUnlocks.IsUnlocked(m_weapon)) gameObject.SetActive(false); // Nothing to find
        }

        // Unlocks and equips the weapon.
        protected override void OnCollect(GameObject player)
        {
            WeaponUnlocks.Unlock(m_weapon); // Switcher equips it
            OnAnyWeaponPicked?.Invoke(this); // Tutorial shot
        }
    }
}
