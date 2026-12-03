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
        public Sprite dashIcon;
        public Sprite burstIcon;

        [Header("Small round prompt")]
        public GameObject roundPrompt;
        public TMP_Text promptTitle;
        public TMP_Text promptDetail;

        private float scrapNoticeUntil;
        private int recentScrap;

        private void Start()
        {
            if (wallet != null)
            {
                wallet.ScrapEarned += OnScrapEarned;
            }
        }

        private void LateUpdate()
        {
            if (game == null || game.Player == null)
            {
                return;
            }

            UpdateStatus();
            UpdateActions();
            UpdatePrompt();
        }

        private void UpdateStatus()
        {
            float health = game.Player.Health / (float)PrototypePlayer.MaxHealth;
            healthFill.fillAmount = health;
            healthFill.color = health <= 0.34f ? new Color(1f, 0.4f, 0.4f) : Color.white;
            healthLabel.text = "HP " + game.Player.Health + " / " + PrototypePlayer.MaxHealth;

            int seconds = Mathf.CeilToInt(game.Remaining);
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

        private void UpdateActions()
        {
            primaryGun.ShowWeapon(game.config.gun, "RIFLE", "1", !game.SpreadLoadout);
            spreadGun.ShowWeapon(game.config.shotgun, "SHOTGUN", "2", game.SpreadLoadout);
            dash.ShowAction(dashIcon, "DASH", "SHIFT", game.Player.DashRemaining, PrototypePlayer.DashCooldown, true);
            burst.ShowAction(burstIcon, "BURST", "RMB", game.Player.BurstRemaining, PrototypePlayer.BurstCooldown, true);

            for (int index = 0; index < abilitySlots.Length; index++)
            {
                AbilityDefinition ability = abilities.GetEquipped(index);
                string key = abilities.slots[index].key.ToString();

                if (ability == null)
                {
                    abilitySlots[index].ShowAction(null, "OPEN SLOT", key, 0f, 1f, false);
                }
                else
                {
                    abilitySlots[index].ShowAction(ability.icon, ability.displayName.ToUpperInvariant(), key,
                        abilities.GetCooldownRemaining(index), ability.cooldown, true);
                }
            }
        }

        private void UpdatePrompt()
        {
            roundPrompt.SetActive(!game.Playing);

            switch (game.State)
            {
                case RoundState.Ready:
                    promptTitle.text = "PRESS ANY KEY TO START";
                    promptDetail.text = "WASD move   /   Mouse aim   /   Left click fire";
                    break;
                case RoundState.Paused:
                    promptTitle.text = "PAUSED";
                    promptDetail.text = "Esc to resume";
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
