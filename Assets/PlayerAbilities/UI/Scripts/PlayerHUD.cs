using System.Collections.Generic;
using Talos.Prototype;
using TMPro;
using UnityEngine;

namespace Talos.Abilities
{
    // Updates a saved Canvas. Every bar, icon and label is a normal child object
    // that teammates can select and move in the Editor.
    public sealed class PlayerHUD : MonoBehaviour
    {
        [Header("Scene connections")]
        public PrototypeGame game;
        public PlayerAbilities abilities;
        public PlayerWallet wallet;
        [Tooltip("When enabled, WeaponHUD supplies the gun and burst cards.")]
        public bool useWeaponLoadout;

        [Header("Status display")]
        public UnityEngine.UI.Image healthFill;
        public TMP_Text healthLabel;
        public TMP_Text timerLabel;
        public TMP_Text killsLabel;
        public TMP_Text scrapLabel;
        public TMP_Text scrapGainLabel;

        [Header("Action cards")]
        public HudActionSlot primaryGun;
        public HudActionSlot spreadGun;
        public HudActionSlot dash;
        public HudActionSlot burst;
        public HudActionSlot[] abilitySlots;
        [Tooltip("Cards in this group follow the player's configured slot list.")]
        public RectTransform abilityBar;
        public HudActionSlot abilitySlotPrefab;
        public Sprite dashIcon;
        public Sprite burstIcon;

        [Header("Small round prompt")]
        public GameObject roundPrompt;
        public GameObject statsPanel;
        public TMP_Text promptTitle;
        public TMP_Text promptDetail;
        public Vector2 promptPosition = new Vector2(0f, 20f);
        public Vector2 defeatPromptPosition = new Vector2(0f, 180f);

        private float scrapNoticeUntil;
        private int recentScrap;

        private void Start()
        {
            SyncAbilitySlots();

            if (wallet != null)
            {
                wallet.ScrapEarned += OnScrapEarned;
            }
        }

        public bool CanMoveAbilities
        {
            get
            {
                return game != null && game.State == RoundState.Paused &&
                    abilities != null && abilities.EquipmentChangesAllowed;
            }
        }

        // The default cards are saved in the scene. If a teammate adds another
        // configured slot, use the same card prefab instead of requiring new HUD code.
        public void SyncAbilitySlots()
        {
            if (abilities == null || abilityBar == null || abilitySlotPrefab == null)
            {
                return;
            }

            List<HudActionSlot> cards = new List<HudActionSlot>(
                abilityBar.GetComponentsInChildren<HudActionSlot>(true));

            while (cards.Count < abilities.SlotCount)
            {
                cards.Add(Instantiate(abilitySlotPrefab, abilityBar));
            }

            abilitySlots = new HudActionSlot[abilities.SlotCount];

            for (int index = 0; index < cards.Count; index++)
            {
                cards[index].gameObject.SetActive(index < abilities.SlotCount);

                if (index >= abilities.SlotCount)
                {
                    continue;
                }

                abilitySlots[index] = cards[index];
                string key = abilities.slots[index] == null ? "" : abilities.slots[index].key.ToString();
                cards[index].name = "Ability Slot " + (index + 1) + " - " + key;
                cards[index].keyLabel.text = key;
                AbilitySlotDrag drag = cards[index].GetComponent<AbilitySlotDrag>();
                drag.hud = this;
                drag.slotIndex = index;
                cards[index].frame.raycastTarget = true;

                // Show the starting loadout in the Editor too, before pressing Play.
                if (!Application.isPlaying)
                {
                    AbilityDefinition ability = abilities.slots[index]?.startingAbility;
                    string title = ability == null ? "OPEN SLOT" : ability.displayName.ToUpperInvariant();

                    if (ability != null && ability.activation != AbilityActivation.KeyPress)
                    {
                        key = "AUTO";
                    }

                    cards[index].ShowAction(ability == null ? null : ability.icon,
                        title, key, 0f, 1f, ability != null);
                }
            }
        }

        private void LateUpdate()
        {
            if (game == null || game.Player == null)
            {
                return;
            }

            UpdateStatus();

            if (abilitySlots.Length != abilities.SlotCount)
            {
                SyncAbilitySlots();
            }

            UpdateActions();
            UpdatePrompt();
        }

        private void UpdateStatus()
        {
            float health = game.Player.Health / (float)game.Player.MaximumHealth;
            healthFill.fillAmount = health;
            healthFill.color = health <= 0.34f ? new Color(1f, 0.4f, 0.4f) : Color.white;
            healthLabel.text = "HP " + game.Player.Health + " / " + game.Player.MaximumHealth;

            int seconds = Mathf.FloorToInt(game.Elapsed);
            timerLabel.text = string.Format("{0:00}:{1:00}", seconds / 60, seconds % 60);
            killsLabel.text = "KILLS  " + game.Kills;
            scrapLabel.text = "SCRAP  " + (wallet == null ? 0 : wallet.Balance);

            // Clear old rewards when a new run begins. Show a short +amount beside
            // the wallet so kills feel connected to the money the player earns.
            if (game.Kills == 0)
            {
                scrapNoticeUntil = 0f;
                recentScrap = 0;
            }

            scrapGainLabel.text = Time.unscaledTime < scrapNoticeUntil ? "+" + recentScrap : "";
        }

        public void UpdateActions()
        {
            if (!useWeaponLoadout)
            {
                primaryGun.ShowWeapon(game.config.gun, "RIFLE", "1", !game.SpreadLoadout);
                spreadGun.ShowWeapon(game.config.shotgun, "SHOTGUN", "2", game.SpreadLoadout);
                burst.ShowAction(burstIcon, "BURST", "RMB", game.Player.BurstRemaining, PrototypePlayer.BurstCooldown, true);
            }

            dash.ShowAction(dashIcon, "DASH", "SHIFT", game.Player.DashRemaining, game.Player.DashCooldownDuration, true);

            for (int index = 0; index < abilitySlots.Length; index++)
            {
                AbilityDefinition ability = abilities.GetEquipped(index);
                string key = abilities.slots[index] == null ? "" : abilities.slots[index].key.ToString();

                if (ability == null)
                {
                    abilitySlots[index].ShowAction(null, "OPEN SLOT", key, 0f, 1f, false);
                }
                else
                {
                    if (ability.activation != AbilityActivation.KeyPress)
                    {
                        key = "AUTO";
                    }

                    abilitySlots[index].ShowAction(ability.icon, ability.displayName.ToUpperInvariant(), key,
                        abilities.GetCooldownRemaining(index), abilities.GetCooldownDuration(index), true);
                }
            }
        }

        private void UpdatePrompt()
        {
            // Keep the body visible during the death animation. The result panel
            // sits above it afterwards, rather than covering the last frame.
            roundPrompt.SetActive(!game.Playing && !game.Player.IsDying
                && (statsPanel == null || !statsPanel.activeSelf));
            RectTransform promptRect = (RectTransform)roundPrompt.transform;
            promptRect.anchoredPosition = game.State == RoundState.Defeat
                ? defeatPromptPosition : promptPosition;

            switch (game.State)
            {
                case RoundState.Ready:
                    promptTitle.text = "PRESS ANY KEY TO START";
                    promptDetail.text = "WASD move   /   Mouse aim   /   Left click fire";
                    break;
                case RoundState.Paused:
                    promptTitle.text = "PAUSED";
                    promptDetail.text = "Drag slots / Click a gun to change it / Esc resume";
                    break;
                case RoundState.Victory:
                    promptTitle.text = "YOU SURVIVED";
                    promptDetail.text = "R to play again";
                    break;
                case RoundState.Defeat:
                    promptTitle.text = "YOU DIED";
                    promptDetail.text = "R to retry";
                    break;
            }
        }

        private void OnScrapEarned(int amount)
        {
            if (Time.unscaledTime >= scrapNoticeUntil)
            {
                recentScrap = 0;
            }

            recentScrap += amount;
            scrapNoticeUntil = Time.unscaledTime + 1.1f;
        }

        private void OnDestroy()
        {
            if (wallet != null)
            {
                wallet.ScrapEarned -= OnScrapEarned;
            }
        }
    }
}
