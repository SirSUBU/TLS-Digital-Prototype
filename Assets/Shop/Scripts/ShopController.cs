using System;
using Talos.Abilities;
using Talos.Progression;
using Talos.Prototype;
using Talos.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Talos.Shop
{
    public enum ShopItemState
    {
        Available,
        TooExpensive,
        Owned,
        MaxRank,
        SlotsFull,
        Unavailable
    }

    // Shop rules only: opening/closing, prices and purchases. ShopWindow draws it.
    // Money always moves first (PlayerWallet.TrySpend), then the item is granted.
    [DisallowMultipleComponent]
    public sealed class ShopController : MonoBehaviour
    {
        [Header("Scene connections")]
        public PrototypeGame game;
        public PlayerWallet wallet;
        public PlayerAbilities abilities;
        public PlayerWeapons weapons;
        public PlayerStats stats;

        [Header("Items and prices")]
        public ShopCatalog catalog;

        public bool IsOpen { get; private set; }

        public event Action<bool> OpenChanged;
        public event Action<ShopEntry> Purchased;

        private bool pausedByShop;
        private float nextAutoOpen;
        private int roundStartFrame = -1;

        public bool CanOpen
        {
            get
            {
                return game != null && (game.State == RoundState.Playing || game.State == RoundState.Paused)
                    && !game.Player.IsDying;
            }
        }

        private void Start()
        {
            if (game == null || catalog == null)
            {
                Debug.LogError("Assign Game Manager and Shop Catalog on the Shop.", this);
                enabled = false;
                return;
            }

            wallet = wallet != null ? wallet : game.Player.GetComponent<PlayerWallet>();
            abilities = abilities != null ? abilities : game.Player.GetComponent<PlayerAbilities>();
            weapons = weapons != null ? weapons : game.Player.weapons;
            stats = stats != null ? stats : game.Player.stats;
            game.StateChanged += OnStateChanged;
            game.RoundStarted += OnRoundStarted;
            OnRoundStarted();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;

            // Pressing the shop key to start a round should not also open the shop.
            bool startedThisFrame = Time.frameCount == roundStartFrame;

            if (!startedThisFrame && keyboard != null && catalog.openKey != Key.None
                && keyboard[catalog.openKey].wasPressedThisFrame)
            {
                Toggle();
            }

            if (catalog.openEverySeconds > 0f && game.Playing && game.Elapsed >= nextAutoOpen)
            {
                nextAutoOpen += catalog.openEverySeconds;
                Open();
            }
        }

        public void Toggle()
        {
            if (IsOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        public void Open()
        {
            if (IsOpen || !CanOpen)
            {
                return;
            }

            pausedByShop = game.Playing;

            if (pausedByShop)
            {
                game.TogglePause();
            }

            SetOpen(true);
        }

        // "Resume Battle". Only unpauses if the shop was the one that paused.
        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            bool resume = pausedByShop && game.State == RoundState.Paused;
            SetOpen(false);

            if (resume)
            {
                game.TogglePause();
            }
        }

        public int GetPrice(ShopEntry entry)
        {
            if (entry == null)
            {
                return 0;
            }

            if (entry.Category == ShopCategory.Upgrades && stats != null)
            {
                return entry.price + entry.priceIncreasePerRank * stats.GetRank(entry.upgrade);
            }

            return entry.price;
        }

        public int GetRank(ShopEntry entry)
        {
            return entry == null || entry.upgrade == null || stats == null ? 0 : stats.GetRank(entry.upgrade);
        }

        public bool IsEquipped(ShopEntry entry)
        {
            if (entry == null)
            {
                return false;
            }

            if (entry.ability != null)
            {
                return abilities != null && FindAbilitySlot(entry.ability) >= 0;
            }

            if (entry.weapon != null)
            {
                return weapons != null && FindWeaponSlot(entry.weapon) >= 0;
            }

            return entry.upgrade != null && stats != null && FindSupportSlot(entry.upgrade) >= 0;
        }

        public float BoostRemaining(ShopEntry entry)
        {
            return entry == null || entry.upgrade == null || stats == null ? 0f : stats.PowerUpRemaining(entry.upgrade);
        }

        public ShopItemState GetState(ShopEntry entry)
        {
            if (entry == null || !entry.IsValid || wallet == null)
            {
                return ShopItemState.Unavailable;
            }

            if (entry.ability != null)
            {
                if (abilities == null || abilities.catalog == null
                    || Array.IndexOf(abilities.catalog, entry.ability) < 0 || !entry.ability.IsReady())
                {
                    return ShopItemState.Unavailable;
                }

                if (abilities.IsUnlocked(entry.ability))
                {
                    return ShopItemState.Owned;
                }

                // Bought abilities go straight onto the action bar, so one must be open.
                if (FindAbilitySlot(null) < 0)
                {
                    return ShopItemState.SlotsFull;
                }

                return wallet.CanAfford(GetPrice(entry)) ? ShopItemState.Available : ShopItemState.TooExpensive;
            }

            switch (entry.Category)
            {
                case ShopCategory.Weapons:
                    if (weapons == null || weapons.catalog == null || Array.IndexOf(weapons.catalog, entry.weapon) < 0
                        || !entry.weapon.IsReady())
                    {
                        return ShopItemState.Unavailable;
                    }

                    if (weapons.IsUnlocked(entry.weapon))
                    {
                        return ShopItemState.Owned;
                    }

                    break;

                case ShopCategory.Upgrades:
                    if (stats == null || stats.catalog == null || Array.IndexOf(stats.catalog, entry.upgrade) < 0)
                    {
                        return ShopItemState.Unavailable;
                    }

                    if (!stats.CanUpgrade(entry.upgrade))
                    {
                        return ShopItemState.MaxRank;
                    }

                    // Upgrades only count while equipped, so a new one needs a free slot.
                    if (FindSupportSlot(entry.upgrade) < 0 && FindSupportSlot(null) < 0)
                    {
                        return ShopItemState.SlotsFull;
                    }

                    break;

                case ShopCategory.Boosts:
                    if (stats == null || stats.catalog == null || Array.IndexOf(stats.catalog, entry.upgrade) < 0)
                    {
                        return ShopItemState.Unavailable;
                    }

                    break;
            }

            return wallet.CanAfford(GetPrice(entry)) ? ShopItemState.Available : ShopItemState.TooExpensive;
        }

        public int GetSalePrice(ShopEntry entry)
        {
            return Mathf.FloorToInt(GetPrice(entry) * Mathf.Clamp01(catalog.weaponResaleFraction));
        }

        public bool TrySell(ShopEntry entry)
        {
            if (!IsOpen || catalog == null || catalog.entries == null || Array.IndexOf(catalog.entries, entry) < 0
                || entry == null || entry.weapon == null || GetState(entry) != ShopItemState.Owned)
            {
                return false;
            }

            if (!weapons.TrySell(entry.weapon))
            {
                return false;
            }

            wallet.AddScrap(GetSalePrice(entry));
            return true;
        }

        public bool TryBuy(ShopEntry entry)
        {
            if (!IsOpen || GetState(entry) != ShopItemState.Available)
            {
                return false;
            }

            int price = GetPrice(entry);

            if (!wallet.TrySpend(price))
            {
                return false;
            }

            if (!Grant(entry))
            {
                // Every rule is checked above, so this is a safety net only.
                wallet.AddScrap(price);
                return false;
            }

            Purchased?.Invoke(entry);
            return true;
        }

        private bool Grant(ShopEntry entry)
        {
            if (entry.ability != null)
            {
                return abilities.Unlock(entry.ability) && abilities.TryEquip(FindAbilitySlot(null), entry.ability);
            }

            switch (entry.Category)
            {
                case ShopCategory.Weapons:
                    if (!weapons.Unlock(entry.weapon))
                    {
                        return false;
                    }

                    // Fill an empty gun slot. Otherwise the player clicks a gun card to swap.
                    int emptyGun = FindWeaponSlot(null);

                    if (emptyGun >= 0)
                    {
                        weapons.TryEquip(emptyGun, entry.weapon);
                    }

                    return true;

                case ShopCategory.Upgrades:
                    if (!stats.TryUpgrade(entry.upgrade))
                    {
                        return false;
                    }

                    if (FindSupportSlot(entry.upgrade) < 0)
                    {
                        stats.TryEquip(FindSupportSlot(null), entry.upgrade);
                    }

                    return true;

                default:
                    return stats.TryApplyPowerUp(entry.upgrade);
            }
        }

        // The action-bar slot holding this ability, or the first open one for null.
        public int FindAbilitySlot(AbilityDefinition ability)
        {
            for (int slot = 0; slot < abilities.SlotCount; slot++)
            {
                if (abilities.GetEquipped(slot) == ability)
                {
                    return slot;
                }
            }

            return -1;
        }

        private int FindWeaponSlot(WeaponDefinition weapon)
        {
            for (int slot = 0; slot < weapons.SlotCount; slot++)
            {
                if (weapons.GetEquipped(slot) == weapon)
                {
                    return slot;
                }
            }

            return -1;
        }

        private int FindSupportSlot(StatUpgrade upgrade)
        {
            for (int slot = 0; slot < stats.SlotCount; slot++)
            {
                if (stats.GetEquipped(slot) == upgrade)
                {
                    return slot;
                }
            }

            return -1;
        }

        private void SetOpen(bool open)
        {
            IsOpen = open;

            if (!open)
            {
                pausedByShop = false;
            }

            OpenChanged?.Invoke(open);
        }

        private void OnStateChanged(RoundState state)
        {
            // Esc/P resumes through Game Manager; close without pausing again.
            if (state != RoundState.Paused && IsOpen)
            {
                SetOpen(false);
            }
        }

        private void OnRoundStarted()
        {
            nextAutoOpen = catalog.openEverySeconds;
            roundStartFrame = Time.frameCount;

            if (IsOpen)
            {
                SetOpen(false);
            }
        }

        private void OnDestroy()
        {
            if (game != null)
            {
                game.StateChanged -= OnStateChanged;
                game.RoundStarted -= OnRoundStarted;
            }
        }
    }
}
