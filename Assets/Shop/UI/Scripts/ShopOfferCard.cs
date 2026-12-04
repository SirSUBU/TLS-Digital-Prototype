using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Talos.Shop
{
    // One saved card in the shop list. ShopWindow supplies the entry; this only
    // changes the card's images and labels.
    public sealed class ShopOfferCard : MonoBehaviour
    {
        public Button button;
        public Image background;
        public Sprite normalBackground;
        public Sprite selectedBackground;

        [Header("Icon")]
        public Image iconTile;
        public Image icon;
        public GameObject rankBadge;
        public TMP_Text rankLabel;

        [Header("Text")]
        public GameObject tagPill;
        public TMP_Text tagLabel;
        public TMP_Text nameLabel;
        public Image underline;
        public TMP_Text descriptionLabel;

        [Header("Price")]
        public TMP_Text priceLabel;
        public Image scrapIcon;

        public ShopEntry Entry { get; private set; }

        private static readonly Regex Numbers =
            new Regex(@"[+-]?\d+(\.\d+)?(%|x| ?HP| ?sec(onds)?| ?s\b)?", RegexOptions.Compiled);

        private static readonly string[] Roman = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };

        public void Bind(ShopEntry entry)
        {
            Entry = entry;
        }

        public void Refresh(ShopController shop, bool selected)
        {
            ShopCatalog catalog = shop.catalog;
            ShopEntry entry = Entry;
            ShopItemState state = shop.GetState(entry);
            Color rarity = catalog.RarityColor(entry.rarity);
            int rank = shop.GetRank(entry);

            background.sprite = selected ? selectedBackground : normalBackground;
            iconTile.color = rarity;
            underline.color = rarity;
            icon.sprite = entry.Icon;
            icon.enabled = entry.Icon != null;

            string title = entry.DisplayName;

            if (entry.Category == ShopCategory.Upgrades && entry.upgrade.maxRank > 1)
            {
                // Show the rank being bought, like "Rapid Fire II".
                int shown = Mathf.Clamp(state == ShopItemState.MaxRank ? rank : rank + 1, 1, Roman.Length);
                title += " " + Roman[shown - 1];
            }

            nameLabel.text = title;
            descriptionLabel.text = Highlight(entry.Description, catalog.highlightColor) + StatusLine(shop, entry, state, rank);

            rankBadge.SetActive(rank > 0);
            rankLabel.text = rank.ToString();

            string tagText = TagText(shop, entry, state);
            tagPill.SetActive(tagText.Length > 0);
            tagLabel.text = tagText;

            bool forSale = state == ShopItemState.Available || state == ShopItemState.TooExpensive
                || state == ShopItemState.SlotsFull;
            scrapIcon.enabled = forSale;
            priceLabel.text = forSale ? shop.GetPrice(entry).ToString("N0") : "-";
            priceLabel.color = state == ShopItemState.TooExpensive ? new Color(1f, 0.45f, 0.4f) : Color.white;

            // Dim cards that cannot be bought, but keep them readable and selectable.
            bool active = state == ShopItemState.Available;
            Color text = active ? Color.white : new Color(0.7f, 0.74f, 0.8f);
            nameLabel.color = text;
            icon.color = active || state == ShopItemState.TooExpensive ? Color.white : new Color(0.6f, 0.6f, 0.65f);
        }

        private static string TagText(ShopController shop, ShopEntry entry, ShopItemState state)
        {
            switch (state)
            {
                case ShopItemState.Owned:
                    return shop.IsEquipped(entry) ? "EQUIPPED" : "OWNED";
                case ShopItemState.MaxRank:
                    return "MAX";
                case ShopItemState.SlotsFull:
                    return "SLOTS FULL";
                case ShopItemState.Unavailable:
                    return "LOCKED";
            }

            if (entry.Category == ShopCategory.Boosts && shop.BoostRemaining(entry) > 0f)
            {
                return "ACTIVE " + Mathf.CeilToInt(shop.BoostRemaining(entry)) + "s";
            }

            return entry.Category == ShopCategory.Weapons ? "UNIQUE" : "";
        }

        private static string StatusLine(ShopController shop, ShopEntry entry, ShopItemState state, int rank)
        {
            string line;

            switch (entry.Category)
            {
                case ShopCategory.Weapons when entry.ability != null:
                    line = AbilityLine(shop, entry, state);
                    break;
                case ShopCategory.Weapons:
                    line = state == ShopItemState.Owned && !shop.IsEquipped(entry)
                        ? "Owned. Click a gun card while paused to equip it."
                        : "";
                    break;
                case ShopCategory.Upgrades:
                    line = "Rank " + rank + " / " + entry.upgrade.maxRank;

                    if (state == ShopItemState.SlotsFull)
                    {
                        line += "   All support slots are full.";
                    }

                    break;
                default:
                    line = "Buying again refreshes the timer.";
                    break;
            }

            return line.Length == 0 ? "" : "\n<color=#8C96A3>" + line + "</color>";
        }

        private static string AbilityLine(ShopController shop, ShopEntry entry, ShopItemState state)
        {
            if (state == ShopItemState.SlotsFull)
            {
                return "All ability slots are full.";
            }

            int slot = shop.FindAbilitySlot(state == ShopItemState.Owned ? entry.ability : null);

            if (slot < 0 || shop.abilities.slots[slot] == null)
            {
                return "";
            }

            bool automatic = entry.ability.activation != Talos.Abilities.AbilityActivation.KeyPress;
            string where = automatic ? "slot " + (slot + 1) + ", fires automatically"
                : "key " + shop.abilities.slots[slot].key;
            return (state == ShopItemState.Owned ? "Equipped: " : "Equips to ") + where + ".";
        }

        private static string Highlight(string text, Color color)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "";
            }

            string hex = ColorUtility.ToHtmlStringRGB(color);
            return Numbers.Replace(text, match => "<color=#" + hex + ">" + match.Value + "</color>");
        }
    }
}
