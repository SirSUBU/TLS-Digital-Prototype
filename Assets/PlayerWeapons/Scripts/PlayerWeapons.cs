using System;
using System.Collections.Generic;
using Talos.Abilities;
using Talos.Prototype;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Talos.Weapons
{
    // Owns the gun loadout and attack timers. Movement stays on PrototypePlayer.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PrototypePlayer))]
    public class PlayerWeapons : MonoBehaviour
    {
        [Serializable]
        public class WeaponSlot
        {
            public Key key;
            public WeaponDefinition startingWeapon;
        }

        [Header("Scene connections")]
        public PrototypeGame game;
        public Transform muzzle;

        [Min(0f)]
        public float muzzleDistance = 0.65f;

        [Header("Available weapons")]
        public WeaponDefinition[] catalog;
        public WeaponDefinition[] startingUnlocked;

        [Header("Gun slots")]
        public WeaponSlot[] slots;

        public event Action LoadoutChanged;
        public event Action<Vector2> PrimaryFired;

        public int ActiveSlot { get; private set; }
        public bool EquipmentChangesAllowed { get; private set; }

        private WeaponDefinition[] equipped;
        private readonly HashSet<WeaponDefinition> unlocked = new HashSet<WeaponDefinition>();
        private readonly List<AbilityProjectile> shots = new List<AbilityProjectile>();
        private RoundState previousState;
        private bool initialized;
        private bool gameplayInputEnabled = true;
        private float nextShotTime;
        private float nextBurstTime;
        private float lastBurstDuration;

        public int SlotCount
        {
            get
            {
                return slots == null ? 0 : slots.Length;
            }
        }

        public WeaponDefinition ActiveWeapon
        {
            get
            {
                return GetEquipped(ActiveSlot);
            }
        }

        public float BurstRemaining
        {
            get
            {
                return Mathf.Max(0f, nextBurstTime - Time.time);
            }
        }

        public float BurstDuration
        {
            get
            {
                if (BurstRemaining > 0f)
                {
                    return lastBurstDuration;
                }

                if (ActiveWeapon == null)
                {
                    return 0f;
                }

                float interval = ActiveWeapon.burstAttack.cooldown;
                return game.Player.stats == null ? interval : game.Player.stats.ProcInterval(interval);
            }
        }

        private void Start()
        {
            if (game == null || muzzle == null)
            {
                Debug.LogError("Assign Game Manager and Weapon Muzzle on Player Weapons.", this);
                enabled = false;
                return;
            }

            initialized = true;
            previousState = game.State;
            game.StateChanged += OnRoundStateChanged;
            ResetForNewRun();
        }

        // PrototypePlayer calls this before reading fire input, so a key press
        // selects the new gun before a shot is made in that same frame.
        public void ReadSelectionInput()
        {
            Keyboard keyboard = Keyboard.current;

            if (!initialized || !gameplayInputEnabled || keyboard == null)
            {
                return;
            }

            for (int index = 0; index < SlotCount; index++)
            {
                WeaponSlot slot = slots[index];

                if (slot != null && slot.key != Key.None && keyboard[slot.key].wasPressedThisFrame)
                {
                    TrySelect(index);
                }
            }
        }

        public bool TrySelect(int slot)
        {
            if (GetEquipped(slot) == null)
            {
                return false;
            }

            ActiveSlot = slot;
            LoadoutChanged?.Invoke();
            return true;
        }

        public bool TryFire(Vector2 direction, bool useBurst)
        {
            if (!initialized || !gameplayInputEnabled || !game.Playing || ActiveWeapon == null)
            {
                return false;
            }

            if (direction.sqrMagnitude < 0.001f || game.Player.Health <= 0)
            {
                return false;
            }

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return false;
            }

            AbilityDefinition attack = ActiveWeapon.primaryAttack;
            float readyAt = nextShotTime;

            if (useBurst)
            {
                attack = ActiveWeapon.burstAttack;
                readyAt = nextBurstTime;
            }

            if (attack == null || !attack.IsReady() || Time.time < readyAt)
            {
                return false;
            }

            shots.RemoveAll(ShotWasDestroyed);
            ProjectileVolley.Fire(game, attack, muzzle.position, direction, muzzleDistance, shots);

            if (useBurst)
            {
                // One burst timer belongs to the player, not the equipped gun.
                // Selecting, replacing or dragging a gun never touches this time.
                lastBurstDuration = game.Player.stats == null
                    ? Mathf.Max(0.1f, attack.cooldown)
                    : game.Player.stats.ProcInterval(attack.cooldown);
                nextBurstTime = Time.time + lastBurstDuration;
            }
            else
            {
                float interval = game.Player.stats == null
                    ? Mathf.Max(0.1f, attack.cooldown)
                    : game.Player.stats.PrimaryInterval(attack.cooldown);
                nextShotTime = Time.time + interval;
                PrimaryFired?.Invoke(direction.normalized);
            }

            return true;
        }

        public WeaponDefinition GetEquipped(int slot)
        {
            if (!IsValidSlot(slot))
            {
                return null;
            }

            return equipped[slot];
        }

        public bool IsUnlocked(WeaponDefinition weapon)
        {
            return weapon != null && unlocked.Contains(weapon);
        }

        // The shop checks the price and pays PlayerWallet before granting ownership.
        public bool Unlock(WeaponDefinition weapon)
        {
            if (!initialized || weapon == null || !weapon.IsReady()
                || catalog == null || Array.IndexOf(catalog, weapon) < 0)
            {
                return false;
            }

            bool added = unlocked.Add(weapon);

            if (added)
            {
                LoadoutChanged?.Invoke();
            }

            return added;
        }

        public bool CanSell(WeaponDefinition weapon)
        {
            return EquipmentChangesAllowed && IsUnlocked(weapon) && unlocked.Count > 1;
        }

        public bool TrySell(WeaponDefinition weapon)
        {
            if (!CanSell(weapon))
            {
                return false;
            }

            unlocked.Remove(weapon);
            int slot = Array.IndexOf(equipped, weapon);
            if (slot >= 0)
            {
                equipped[slot] = null;
                if (slot == ActiveSlot)
                {
                    ActiveSlot = Array.FindIndex(equipped, gun => gun != null);
                    if (ActiveSlot < 0)
                    {
                        // The remaining gun may be owned but not on the action bar.
                        equipped[slot] = Array.Find(catalog, IsUnlocked);
                        ActiveSlot = slot;
                    }
                }
            }

            LoadoutChanged?.Invoke();
            return true;
        }

        public bool CanEquip(int slot, WeaponDefinition weapon)
        {
            if (!EquipmentChangesAllowed || !IsValidSlot(slot) || !IsUnlocked(weapon))
            {
                return false;
            }

            for (int index = 0; index < equipped.Length; index++)
            {
                if (index != slot && equipped[index] == weapon)
                {
                    return false;
                }
            }

            return weapon.IsReady();
        }

        public bool TryEquip(int slot, WeaponDefinition weapon)
        {
            if (!CanEquip(slot, weapon))
            {
                return false;
            }

            equipped[slot] = weapon;
            LoadoutChanged?.Invoke();
            return true;
        }

        public bool TrySwapSlots(int from, int to)
        {
            if (!EquipmentChangesAllowed || !IsValidSlot(from) || !IsValidSlot(to)
                || from == to || equipped[from] == null)
            {
                return false;
            }

            WeaponDefinition moved = equipped[from];
            equipped[from] = equipped[to];
            equipped[to] = moved;

            // Keep holding the same gun even though its shortcut moved.
            if (ActiveSlot == from)
            {
                ActiveSlot = to;
            }
            else if (ActiveSlot == to)
            {
                ActiveSlot = from;
            }

            LoadoutChanged?.Invoke();
            return true;
        }

        // Clicking a paused gun card cycles through owned, unequipped weapons.
        public bool TryEquipNext(int slot)
        {
            if (!IsValidSlot(slot) || catalog == null || catalog.Length == 0)
            {
                return false;
            }

            int current = Array.IndexOf(catalog, equipped[slot]);

            for (int offset = 1; offset <= catalog.Length; offset++)
            {
                WeaponDefinition candidate = catalog[(current + offset) % catalog.Length];

                if (candidate != equipped[slot] && TryEquip(slot, candidate))
                {
                    return true;
                }
            }

            return false;
        }

        public void SetEquipmentChangesAllowed(bool allowed)
        {
            EquipmentChangesAllowed = allowed;
        }

        public void SetGameplayInputEnabled(bool enabled)
        {
            gameplayInputEnabled = enabled;
        }

        public void ResetForNewRun()
        {
            ClearShots();
            equipped = new WeaponDefinition[SlotCount];
            unlocked.Clear();
            EquipmentChangesAllowed = true;
            gameplayInputEnabled = true;
            nextShotTime = 0f;
            nextBurstTime = 0f;
            lastBurstDuration = 0f;
            ActiveSlot = -1;

            if (startingUnlocked != null)
            {
                foreach (WeaponDefinition weapon in startingUnlocked)
                {
                    Unlock(weapon);
                }
            }

            for (int index = 0; index < SlotCount; index++)
            {
                if (slots[index] != null && TryEquip(index, slots[index].startingWeapon) && ActiveSlot < 0)
                {
                    ActiveSlot = index;
                }
            }

            EquipmentChangesAllowed = !game.Playing;
            LoadoutChanged?.Invoke();
        }

        private void OnRoundStateChanged(RoundState state)
        {
            if (state == RoundState.Playing && previousState != RoundState.Paused)
            {
                ResetForNewRun();
            }

            if (state != RoundState.Playing && state != RoundState.Paused)
            {
                ClearShots();
            }

            EquipmentChangesAllowed = state != RoundState.Playing;
            previousState = state;
        }

        private bool IsValidSlot(int slot)
        {
            return initialized && equipped != null && slot >= 0 && slot < equipped.Length;
        }

        private static bool ShotWasDestroyed(AbilityProjectile shot)
        {
            return shot == null;
        }

        private void ClearShots()
        {
            foreach (AbilityProjectile shot in shots)
            {
                if (shot != null)
                {
                    Destroy(shot.gameObject);
                }
            }

            shots.Clear();
        }

        private void OnDestroy()
        {
            if (game != null)
            {
                game.StateChanged -= OnRoundStateChanged;
            }

            ClearShots();
        }
    }
}
