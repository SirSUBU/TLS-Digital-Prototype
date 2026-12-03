using System.Collections.Generic;
using Talos.Abilities;
using Talos.Prototype;
using UnityEngine;

namespace Talos.Weapons
{
    // Updates only the gun cards and their shared burst card.
    // PlayerHUD handles health, scrap, dash and ability cards.
    public class WeaponHUD : MonoBehaviour
    {
        public PlayerWeapons weapons;
        public RectTransform weaponBar;
        public HudActionSlot slotPrefab;
        public HudActionSlot[] slots;
        public HudActionSlot burstCard;

        public bool CanEditLoadout
        {
            get
            {
                return weapons != null && weapons.game.State == RoundState.Paused
                    && weapons.EquipmentChangesAllowed;
            }
        }

        private void Start()
        {
            SyncSlots();
        }

        private void LateUpdate()
        {
            if (weapons == null)
            {
                return;
            }

            if (slots == null || slots.Length != weapons.SlotCount)
            {
                SyncSlots();
            }

            RefreshCards();
        }

        public void SyncSlots()
        {
            if (weapons == null || weaponBar == null || slotPrefab == null)
            {
                return;
            }

            List<HudActionSlot> cards = new List<HudActionSlot>(weaponBar.GetComponentsInChildren<HudActionSlot>(true));

            while (cards.Count < weapons.SlotCount)
            {
                cards.Add(Instantiate(slotPrefab, weaponBar));
            }

            slots = new HudActionSlot[weapons.SlotCount];

            for (int index = 0; index < cards.Count; index++)
            {
                cards[index].gameObject.SetActive(index < slots.Length);

                if (index >= slots.Length)
                {
                    continue;
                }

                slots[index] = cards[index];
                slots[index].name = "Gun Slot " + (index + 1);
                WeaponSlotDrag drag = slots[index].GetComponent<WeaponSlotDrag>();
                drag.hud = this;
                drag.slotIndex = index;
                slots[index].frame.raycastTarget = true;
            }

            RefreshCards();
        }

        public void RefreshCards()
        {
            if (weapons == null || slots == null)
            {
                return;
            }

            for (int index = 0; index < slots.Length; index++)
            {
                WeaponDefinition weapon = weapons.GetEquipped(index);

                if (!Application.isPlaying && weapons.slots[index] != null)
                {
                    weapon = weapons.slots[index].startingWeapon;
                }

                string key = weapons.slots[index] == null ? "" : weapons.slots[index].key.ToString();
                key = key.Replace("Digit", "");
                string title = weapon == null ? "OPEN SLOT" : weapon.displayName.ToUpperInvariant();
                Sprite icon = weapon == null ? null : weapon.sprite;
                slots[index].ShowWeapon(icon, title, key, index == weapons.ActiveSlot);
            }

            WeaponDefinition active = weapons.ActiveWeapon;

            if (!Application.isPlaying && weapons.SlotCount > 0)
            {
                active = weapons.slots[0]?.startingWeapon;
            }

            AbilityDefinition burst = active == null ? null : active.burstAttack;
            string burstName = burst == null ? "BURST" : burst.displayName.ToUpperInvariant();
            Sprite burstIcon = burst == null ? null : burst.icon;
            burstCard.ShowAction(burstIcon, burstName, "RMB", weapons.BurstRemaining, weapons.BurstDuration, burst != null);
        }
    }
}
