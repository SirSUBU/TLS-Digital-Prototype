using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Talos.Shop
{
    // Draws the shop. Every frame, image and label is a saved child object that
    // can be moved in the Editor; this script only fills in values.
    public sealed class ShopWindow : MonoBehaviour
    {
        public ShopController shop;

        [Header("Window")]
        public GameObject window;
        public Button openButton;
        public TMP_Text openButtonLabel;
        public Button resumeButton;

        [Header("Tabs: Weapons, Upgrades, Boosts")]
        public Button[] tabButtons;
        public Image[] tabImages;
        public Color tabSelectedColor = new Color(0.12f, 0.36f, 0.85f);
        public Color tabNormalColor = new Color(0.23f, 0.25f, 0.28f);

        [Header("Offer list")]
        public RectTransform listContent;
        public ShopOfferCard cardPrefab;
        public ScrollRect scroll;

        [Header("Footer")]
        public TMP_Text balanceLabel;
        public Button buyButton;
        public Image buyImage;
        public TMP_Text buyTitle;
        public TMP_Text buyDetail;
        public TMP_Text feedbackLabel;
        public Color buyEnabledColor = new Color(0.12f, 0.36f, 0.85f);
        public Color buyDisabledColor = new Color(0.32f, 0.34f, 0.38f);

        private readonly List<ShopOfferCard> cards = new List<ShopOfferCard>();
        private ShopCategory tab = ShopCategory.Weapons;
        private ShopOfferCard selected;
        private float feedbackUntil;

        private void Start()
        {
            if (shop == null || shop.catalog == null || cardPrefab == null)
            {
                Debug.LogError("Assign Shop, its catalog and the card prefab on Shop Window.", this);
                enabled = false;
                return;
            }

            BuildCards();

            for (int index = 0; index < tabButtons.Length; index++)
            {
                ShopCategory category = (ShopCategory)index;
                tabButtons[index].onClick.AddListener(() => SetTab(category));
            }

            openButton.onClick.AddListener(shop.Toggle);
            resumeButton.onClick.AddListener(shop.Close);
            buyButton.onClick.AddListener(BuySelected);
            shop.OpenChanged += OnOpenChanged;
            shop.Purchased += OnPurchased;
            window.SetActive(false);
            openButtonLabel.text = "SHOP / " + shop.catalog.openKey;
        }

        // One card per catalog entry, made from the saved card prefab.
        private void BuildCards()
        {
            foreach (ShopOfferCard old in listContent.GetComponentsInChildren<ShopOfferCard>(true))
            {
                Destroy(old.gameObject);
            }

            if (shop.catalog.entries == null)
            {
                return;
            }

            foreach (ShopEntry entry in shop.catalog.entries)
            {
                if (entry == null || !entry.IsValid)
                {
                    continue;
                }

                ShopOfferCard card = Instantiate(cardPrefab, listContent);
                card.name = "Offer - " + entry.DisplayName;
                card.Bind(entry);
                card.button.onClick.AddListener(() => Select(card));
                cards.Add(card);
            }
        }

        private void Update()
        {
            openButton.interactable = shop.CanOpen;

            if (!shop.IsOpen)
            {
                return;
            }

            Refresh();
        }

        public void SetTab(ShopCategory category)
        {
            tab = category;
            selected = null;

            foreach (ShopOfferCard card in cards)
            {
                bool visible = card.Entry.Category == tab;
                card.gameObject.SetActive(visible);

                if (visible && (selected == null || IsBetterDefault(card)))
                {
                    selected = card;
                }
            }

            if (scroll != null)
            {
                scroll.verticalNormalizedPosition = 1f;
            }

            Refresh();
        }

        // Start on the first item the player can buy now; otherwise the first card.
        private bool IsBetterDefault(ShopOfferCard card)
        {
            return shop.GetState(selected.Entry) != ShopItemState.Available
                && shop.GetState(card.Entry) == ShopItemState.Available;
        }

        public void Select(ShopOfferCard card)
        {
            selected = card;
            Refresh();
        }

        public void BuySelected()
        {
            if (selected == null)
            {
                return;
            }

            ShopItemState state = shop.GetState(selected.Entry);

            if (state == ShopItemState.Owned && selected.Entry.weapon != null)
            {
                if (shop.TrySell(selected.Entry))
                {
                    ShowFeedback("Sold " + selected.Entry.DisplayName, buyEnabledColor);
                }

                Refresh();
                return;
            }

            if (!shop.TryBuy(selected.Entry))
            {
                ShowFeedback(Reason(state), new Color(1f, 0.45f, 0.4f));
            }
        }

        private void Refresh()
        {
            for (int index = 0; index < tabImages.Length; index++)
            {
                tabImages[index].color = index == (int)tab ? tabSelectedColor : tabNormalColor;
            }

            foreach (ShopOfferCard card in cards)
            {
                if (card.gameObject.activeSelf)
                {
                    card.Refresh(shop, card == selected);
                }
            }

            balanceLabel.text = shop.wallet == null ? "0" : shop.wallet.Balance.ToString("N0");

            ShopItemState state = selected == null ? ShopItemState.Unavailable : shop.GetState(selected.Entry);
            bool canBuy = state == ShopItemState.Available;
            bool sellingGun = state == ShopItemState.Owned && selected.Entry.weapon != null;
            bool canSell = sellingGun && shop.weapons.CanSell(selected.Entry.weapon);
            buyButton.interactable = canBuy || canSell;
            buyImage.color = buyButton.interactable ? buyEnabledColor : buyDisabledColor;
            buyTitle.text = selected != null && selected.Entry.Category == ShopCategory.Boosts ? "Activate" : "Buy";
            buyDetail.text = selected == null ? "Select an item" : Reason(state);

            if (sellingGun)
            {
                buyTitle.text = "Sell";
                buyDetail.text = canSell ? "Get " + shop.GetSalePrice(selected.Entry) + " scrap" : "Keep one gun";
            }

            if (Time.unscaledTime >= feedbackUntil)
            {
                feedbackLabel.text = "";
            }
        }

        private string Reason(ShopItemState state)
        {
            switch (state)
            {
                case ShopItemState.Available:
                    return "Cost: " + shop.GetPrice(selected.Entry).ToString("N0");
                case ShopItemState.TooExpensive:
                    return "Need " + (shop.GetPrice(selected.Entry) - shop.wallet.Balance).ToString("N0") + " more";
                case ShopItemState.Owned:
                    return "Already owned";
                case ShopItemState.MaxRank:
                    return "Max rank";
                case ShopItemState.SlotsFull:
                    return "Support slots full";
                default:
                    return "Not available";
            }
        }

        private void OnOpenChanged(bool open)
        {
            window.SetActive(open);

            if (open)
            {
                feedbackUntil = 0f;
                SetTab(tab);
            }
        }

        private void OnPurchased(ShopEntry entry)
        {
            string verb = entry.Category == ShopCategory.Boosts ? "Activated " : "Bought ";
            ShowFeedback(verb + entry.DisplayName, new Color(1f, 0.8f, 0.3f));
        }

        private void ShowFeedback(string message, Color color)
        {
            feedbackLabel.text = message;
            feedbackLabel.color = color;
            feedbackUntil = Time.unscaledTime + 1.5f;
        }

        private void OnDestroy()
        {
            if (shop != null)
            {
                shop.OpenChanged -= OnOpenChanged;
                shop.Purchased -= OnPurchased;
            }
        }
    }
}
