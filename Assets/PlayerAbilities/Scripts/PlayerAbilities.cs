using System;
using System.Collections.Generic;
using Talos.Prototype;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Talos.Abilities
{
    // Add this beside PrototypePlayer. It handles extra abilities without changing
    // movement, guns, enemy AI, the wallet, or the shop screen.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PrototypePlayer))]
    public sealed class PlayerAbilities : MonoBehaviour
    {
        [Serializable]
        public class AbilitySlot
        {
            public string label;
            public Key key;
            [Tooltip("Leave empty to reserve this slot for a purchased or future ability.")]
            public AbilityDefinition startingAbility;
        }

        [Header("Scene connection")]
        public PrototypeGame game;
        [Tooltip("The child transform where projectiles appear, before the aim offset is applied.")]
        public Transform muzzle;
        [Min(0f)]
        public float muzzleDistance = 0.65f;

        [Header("Available abilities")]
        [Tooltip("The shop can read this list. Being listed does not mean an ability is owned.")]
        public AbilityDefinition[] catalog;
        [Tooltip("Abilities owned at the start of each run. Purchases reset on retry.")]
        public AbilityDefinition[] startingUnlocked;

        [Header("Input slots")]
        public AbilitySlot[] slots;

        // UI and shop code can subscribe instead of checking every frame.
        public event Action LoadoutChanged;

        private PrototypePlayer player;
        private AbilityDefinition[] equipped;
        private float[] readyAt;
        private RoundState previousState;
        private bool initialized;
        private bool inputEnabled = true;
        private bool equipmentChangesAllowed;

        private readonly HashSet<AbilityDefinition> unlocked = new HashSet<AbilityDefinition>();
        private readonly Dictionary<AbilityDefinition, float> abilityReadyAt = new Dictionary<AbilityDefinition, float>();
        private readonly List<AbilityProjectile> activeProjectiles = new List<AbilityProjectile>();

        public int SlotCount
        {
            get
            {
                if (slots == null)
                {
                    return 0;
                }

                return slots.Length;
            }
        }

        public bool EquipmentChangesAllowed
        {
            get
            {
                return equipmentChangesAllowed;
            }
        }

        // Start runs after the game manager's Awake has connected the player.
        private void Start()
        {
            player = GetComponent<PrototypePlayer>();

            if (game == null || muzzle == null)
            {
                Debug.LogError("Assign Game Manager and Ability Muzzle on Player Abilities.", this);
                enabled = false;
                return;
            }

            equipped = new AbilityDefinition[SlotCount];
            readyAt = new float[SlotCount];
            initialized = true;
            previousState = game.State;
            game.StateChanged += OnRoundStateChanged;
            ResetForNewRun();
            equipmentChangesAllowed = !game.Playing;
        }

        private void Update()
        {
            if (!CanUseAbilities() || Keyboard.current == null)
            {
                return;
            }

            Vector2 direction = GetAimDirection();

            for (int index = 0; index < SlotCount; index++)
            {
                AbilityDefinition ability = GetEquipped(index);

                if (ability == null || ability.activation != AbilityActivation.KeyPress)
                {
                    continue;
                }

                if (slots[index] != null && slots[index].key != Key.None &&
                    Keyboard.current[slots[index].key].wasPressedThisFrame)
                {
                    TryActivate(index, direction);
                }
            }
        }

        private Vector2 GetAimDirection()
        {
            if (Mouse.current == null || game.View == null)
            {
                return Vector2.right;
            }

            Vector2 pixels = Mouse.current.position.ReadValue();
            Vector3 screenPosition = new Vector3(pixels.x, pixels.y, 10f);
            Vector2 worldPosition = game.View.ScreenToWorldPoint(screenPosition);
            Vector2 direction = worldPosition - (Vector2)muzzle.position;

            if (direction.sqrMagnitude < 0.001f)
            {
                return Vector2.right;
            }

            return direction.normalized;
        }

        private bool CanUseAbilities()
        {
            if (!initialized || !inputEnabled || game == null || !game.Playing || player.Health <= 0)
            {
                return false;
            }

            // A future Canvas-based shop should not fire abilities while clicked.
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return false;
            }

            return true;
        }

        // This is also available to a future input controller. An empty or locked
        // slot returns false, and does not consume its cooldown.
        public bool TryActivate(int slotIndex, Vector2 direction)
        {
            if (!CanUseAbilities() || !IsValidSlot(slotIndex))
            {
                return false;
            }

            AbilityDefinition ability = equipped[slotIndex];

            if (ability == null || ability.activation == AbilityActivation.OrbitWhileEquipped ||
                !ability.IsReady() || !unlocked.Contains(ability) ||
                GetCooldownRemaining(slotIndex) > 0f || direction.sqrMagnitude < 0.001f)
            {
                return false;
            }

            // Remove references to shots that have already hit something or expired.
            activeProjectiles.RemoveAll(IsDestroyed);
            ProjectileVolley.Fire(game, ability, muzzle.position, direction, muzzleDistance, activeProjectiles);

            readyAt[slotIndex] = Time.time + GetCooldownDuration(slotIndex);
            abilityReadyAt[ability] = readyAt[slotIndex];
            return true;
        }

        // Called only after a primary shot succeeds. Each equipped companion
        // attack still checks its own cooldown through TryActivate.
        public void FireWithPrimary(Vector2 direction)
        {
            for (int index = 0; index < SlotCount; index++)
            {
                AbilityDefinition ability = GetEquipped(index);

                if (ability != null && ability.activation == AbilityActivation.WithPrimaryFire)
                {
                    TryActivate(index, direction);
                }
            }
        }

        // Shop boundary: the shop checks/deducts currency. Unlock only records
        // ownership. Call it once the purchase is approved, then optionally equip.
        public bool Unlock(AbilityDefinition ability)
        {
            if (!initialized || !IsInCatalog(ability) || !ability.IsReady() || !unlocked.Add(ability))
            {
                return false;
            }

            LoadoutChanged?.Invoke();
            return true;
        }

        public bool IsUnlocked(AbilityDefinition ability)
        {
            return ability != null && unlocked.Contains(ability);
        }

        // The shop can enable equipment changes during its intermission. It should
        // disable ability input at the same time, then restore both on closing.
        public void SetEquipmentChangesAllowed(bool allowed)
        {
            equipmentChangesAllowed = allowed;
        }

        public void SetGameplayInputEnabled(bool enabled)
        {
            inputEnabled = enabled;
        }

        public bool CanEquip(int slotIndex, AbilityDefinition ability)
        {
            if (!initialized || !equipmentChangesAllowed || !IsValidSlot(slotIndex) ||
                ability == null || !ability.IsReady() || !IsUnlocked(ability))
            {
                return false;
            }

            // One copy per loadout avoids firing the same ability from three keys.
            for (int index = 0; index < equipped.Length; index++)
            {
                if (index != slotIndex && equipped[index] == ability)
                {
                    return false;
                }
            }

            return true;
        }

        public bool TryEquip(int slotIndex, AbilityDefinition ability)
        {
            if (!CanEquip(slotIndex, ability))
            {
                return false;
            }

            equipped[slotIndex] = ability;
            // Keep readyAt unchanged: switching equipment does not reset a cooldown.
            LoadoutChanged?.Invoke();
            return true;
        }

        public AbilityDefinition GetEquipped(int slotIndex)
        {
            if (!initialized || !IsValidSlot(slotIndex))
            {
                return null;
            }

            return equipped[slotIndex];
        }

        public bool TryUnequip(int slotIndex)
        {
            if (!initialized || !equipmentChangesAllowed || !IsValidSlot(slotIndex))
            {
                return false;
            }

            equipped[slotIndex] = null;
            LoadoutChanged?.Invoke();
            return true;
        }

        // Dragging one ability onto another swaps them. Dragging onto an empty
        // slot moves it. Keep both slot timers and each ability's own timer.
        public bool TrySwapSlots(int first, int second)
        {
            if (!initialized || !equipmentChangesAllowed || !IsValidSlot(first) ||
                !IsValidSlot(second) || first == second || equipped[first] == null)
            {
                return false;
            }

            AbilityDefinition movedAbility = equipped[first];
            equipped[first] = equipped[second];
            equipped[second] = movedAbility;
            LoadoutChanged?.Invoke();
            return true;
        }

        public float GetCooldownDuration(int slotIndex)
        {
            AbilityDefinition ability = GetEquipped(slotIndex);

            if (ability == null)
            {
                return 0f;
            }

            if (player.stats != null)
            {
                return player.stats.ProcInterval(ability.cooldown);
            }

            return Mathf.Max(0.1f, ability.cooldown);
        }

        public float GetCooldownRemaining(int slotIndex)
        {
            if (!initialized || !IsValidSlot(slotIndex))
            {
                return 0f;
            }

            float availableAt = readyAt[slotIndex];
            AbilityDefinition ability = equipped[slotIndex];

            // Keep the ability's own timer too. Moving it to another slot must
            // not bypass its cooldown.
            if (ability != null && abilityReadyAt.TryGetValue(ability, out float abilityTime))
            {
                availableAt = Mathf.Max(availableAt, abilityTime);
            }

            return Mathf.Max(0f, availableAt - Time.time);
        }

        // Reset purchases, equipment and cooldowns together. Pausing does NOT call
        // this method, so pausing cannot refill an ability.
        public void ResetForNewRun()
        {
            if (!initialized)
            {
                return;
            }

            ClearProjectiles();
            unlocked.Clear();
            abilityReadyAt.Clear();
            inputEnabled = true;

            if (startingUnlocked != null)
            {
                foreach (AbilityDefinition ability in startingUnlocked)
                {
                    if (IsInCatalog(ability) && ability.IsReady())
                    {
                        unlocked.Add(ability);
                    }
                }
            }

            for (int index = 0; index < SlotCount; index++)
            {
                equipped[index] = null;
                readyAt[index] = 0f;
            }

            equipmentChangesAllowed = true;

            for (int index = 0; index < SlotCount; index++)
            {
                if (slots[index] != null)
                {
                    TryEquip(index, slots[index].startingAbility);
                }
            }

            equipmentChangesAllowed = !game.Playing;
            LoadoutChanged?.Invoke();
        }

        private void OnRoundStateChanged(RoundState state)
        {
            bool startingNewRun = previousState == RoundState.Ready ||
                previousState == RoundState.Victory || previousState == RoundState.Defeat;

            if (state == RoundState.Playing && startingNewRun)
            {
                ResetForNewRun();
            }

            if (state != RoundState.Playing && state != RoundState.Paused)
            {
                ClearProjectiles();
            }

            equipmentChangesAllowed = state != RoundState.Playing;
            previousState = state;
        }

        private bool IsValidSlot(int index)
        {
            return index >= 0 && index < SlotCount && equipped != null && index < equipped.Length;
        }

        private bool IsInCatalog(AbilityDefinition ability)
        {
            return ability != null && catalog != null && Array.IndexOf(catalog, ability) >= 0;
        }

        private static bool IsDestroyed(AbilityProjectile shot)
        {
            return shot == null;
        }

        private void ClearProjectiles()
        {
            foreach (AbilityProjectile shot in activeProjectiles)
            {
                if (shot != null)
                {
                    Destroy(shot.gameObject);
                }
            }

            activeProjectiles.Clear();
        }

        private void OnDestroy()
        {
            if (game != null)
            {
                game.StateChanged -= OnRoundStateChanged;
            }

            ClearProjectiles();
        }
    }
}
