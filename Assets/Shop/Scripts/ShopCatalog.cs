using System;
using Talos.Abilities;
using Talos.Progression;
using Talos.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Talos.Shop
{
    public enum ShopRarity
    {
        Common,
        Rare,
        Legendary
    }

    public enum ShopCategory
    {
        Weapons,
        Upgrades,
        Boosts
    }

    // One row in the shop. Fill in exactly one of Ability, Weapon or Upgrade.
    // Abilities and guns are listed under Weapons. Upgrades with a duration
    // (Overdrive, Guard) are sold as Boosts.
    [Serializable]
    public class ShopEntry
    {
        [Tooltip("An action-bar weapon such as Plasma Bolt or Orbit Guard.")]
        public AbilityDefinition ability;
        [Tooltip("A primary gun (the 1/2 gun slots).")]
        public WeaponDefinition weapon;
        public StatUpgrade upgrade;

        [Min(0)]
        [Tooltip("Scrap cost of the first purchase.")]
        public int price = 100;

        [Min(0)]
        [Tooltip("Added to the price for every rank already owned. Ignored for weapons, abilities and boosts.")]
        public int priceIncreasePerRank = 50;

        [Tooltip("Only changes the card colour.")]
        public ShopRarity rarity;

        public bool IsValid
        {
            get
            {
                int filled = (ability != null ? 1 : 0) + (weapon != null ? 1 : 0) + (upgrade != null ? 1 : 0);
                return filled == 1;
            }
        }

        public ShopCategory Category
        {
            get
            {
                if (ability != null || weapon != null)
                {
                    return ShopCategory.Weapons;
                }

                return upgrade != null && upgrade.durationSeconds > 0f ? ShopCategory.Boosts : ShopCategory.Upgrades;
            }
        }

        public string DisplayName
        {
            get
            {
                if (ability != null)
                {
                    return ability.displayName;
                }

                if (weapon != null)
                {
                    return weapon.displayName;
                }

                return upgrade == null ? "" : upgrade.displayName;
            }
        }

        public string Description
        {
            get
            {
                if (ability != null)
                {
                    return string.IsNullOrWhiteSpace(ability.description)
                        ? Describe("Attack", ability)
                        : ability.description;
                }

                if (weapon != null)
                {
                    // Weapons without written text describe their attacks instead.
                    return string.IsNullOrWhiteSpace(weapon.description)
                        ? Describe("Shot", weapon.primaryAttack) + "  " + Describe("Burst", weapon.burstAttack)
                        : weapon.description;
                }

                return upgrade == null ? "" : upgrade.description;
            }
        }

        private static string Describe(string label, AbilityDefinition attack)
        {
            if (attack == null)
            {
                return "";
            }

            string shots = attack.projectileCount > 1 ? " x" + attack.projectileCount : "";
            return label + ": " + attack.damage + " dmg" + shots + " every " + attack.cooldown.ToString("0.##") + "s.";
        }

        public Sprite Icon
        {
            get
            {
                if (ability != null)
                {
                    return ability.icon;
                }

                if (weapon != null)
                {
                    return weapon.sprite;
                }

                return upgrade == null ? null : upgrade.icon;
            }
        }
    }

    // Everything the shop sells, its prices and when it opens. Edit this asset;
    // the shop window builds one card per valid entry.
    [CreateAssetMenu(menuName = "Talos/Shop Catalog", fileName = "ShopCatalog")]
    public class ShopCatalog : ScriptableObject
    {
        [Header("Opening")]
        public Key openKey = Key.B;

        [Min(0f)]
        [Tooltip("Open the shop automatically every this many seconds of play. 0 = only by key/button.")]
        public float openEverySeconds;

        [Header("Card colours")]
        public Color commonColor = new Color(0.2f, 0.5f, 0.93f);
        public Color rareColor = new Color(0.56f, 0.27f, 0.88f);
        public Color legendaryColor = new Color(0.91f, 0.64f, 0.23f);

        [Tooltip("Colour for numbers in descriptions, e.g. 10% or 8 seconds.")]
        public Color highlightColor = new Color(0.31f, 0.76f, 0.97f);

        [Range(0f, 1f)]
        [Tooltip("Fraction of a primary weapon's purchase price returned when sold.")]
        public float weaponResaleFraction = 0.5f;

        [Header("Items for sale")]
        public ShopEntry[] entries;

        public Color RarityColor(ShopRarity rarity)
        {
            switch (rarity)
            {
                case ShopRarity.Rare:
                    return rareColor;
                case ShopRarity.Legendary:
                    return legendaryColor;
                default:
                    return commonColor;
            }
        }
    }
}
