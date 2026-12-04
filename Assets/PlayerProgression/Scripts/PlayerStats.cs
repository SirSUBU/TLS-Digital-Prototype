using System;
using System.Collections.Generic;
using Talos.Prototype;
using UnityEngine;

namespace Talos.Progression
{
    // Support items change the player's stats, not the shared weapon/ability assets.
    public class PlayerStats : MonoBehaviour
    {
        public PlayerBaseStats baseStats;
        public PlayerExperience experience;
        public StatUpgrade[] catalog;
        [Tooltip("Array size is the number of support slots. Empty entries are intentional.")]
        public StatUpgrade[] startingSupportSlots;

        public event Action StatsChanged;

        private PrototypeGame game;
        private PrototypePlayer player;
        private StatUpgrade[] equipped;
        private readonly Dictionary<StatUpgrade, int> ranks = new Dictionary<StatUpgrade, int>();
        private readonly Dictionary<StatUpgrade, float> powerUps = new Dictionary<StatUpgrade, float>();
        private readonly List<StatUpgrade> expired = new List<StatUpgrade>();
        private float healingProgress;
        private float regenerationStartsAt;

        public bool CanEditSupport
        {
            get
            {
                return game != null && !game.Playing;
            }
        }

        public int SlotCount
        {
            get
            {
                return equipped == null ? 0 : equipped.Length;
            }
        }

        public int MaximumHealth
        {
            get
            {
                return Mathf.Max(1, baseStats.maxHealth + Mathf.RoundToInt(Bonus(PlayerStat.MaxHealth)));
            }
        }

        public float DamageMultiplier
        {
            get
            {
                return Mathf.Max(0f, 1f + Bonus(PlayerStat.AttackDamage));
            }
        }

        public float FireRate
        {
            get
            {
                return Mathf.Clamp(baseStats.fireRate + Bonus(PlayerStat.FireRate), 0.1f, baseStats.maximumRate);
            }
        }

        public float ProcRate
        {
            get
            {
                return Mathf.Clamp(baseStats.procRate + Bonus(PlayerStat.ProcRate), 0.1f, baseStats.maximumRate);
            }
        }

        public float DamageReduction
        {
            get
            {
                return Mathf.Clamp(Bonus(PlayerStat.DamageReduction), 0f, baseStats.maximumDamageReduction);
            }
        }

        public float HealthPerSecond
        {
            get
            {
                return Mathf.Max(0f, baseStats.healthPerSecond + Bonus(PlayerStat.HealthPerSecond));
            }
        }

        public float RegenerationWait
        {
            get
            {
                return Mathf.Max(0f, regenerationStartsAt - Time.time);
            }
        }

        // Call only after real damage, not after an ignored hit during invulnerability.
        public void NotifyDamageTaken()
        {
            regenerationStartsAt = Time.time + baseStats.regenerationDelay;
            healingProgress = 0f;
        }

        public void RefreshStats()
        {
            StatsChanged?.Invoke();
        }

        public void Initialize(PrototypeGame run, PrototypePlayer owner)
        {
            game = run;
            player = owner;
            if (experience != null)
            {
                experience.Initialize(run, owner, this);
            }

            game.StateChanged += OnRoundStateChanged;
            ResetForNewRun();
        }

        public float PrimaryInterval(float baseInterval)
        {
            return Mathf.Max(baseStats.minimumAttackInterval, baseInterval / FireRate);
        }

        public float ProcInterval(float baseInterval)
        {
            return Mathf.Max(baseStats.minimumAttackInterval, baseInterval / ProcRate);
        }

        public int IncomingDamage()
        {
            float seconds = game == null ? 0f : game.Elapsed;
            float scale = baseStats.incomingDamageScale == null ? 1f
                : Mathf.Max(0.1f, baseStats.incomingDamageScale.Evaluate(seconds));
            float damage = baseStats.incomingHitDamage * scale * (1f - DamageReduction);
            return Mathf.Max(1, Mathf.RoundToInt(damage));
        }

        public int GetRank(StatUpgrade upgrade)
        {
            if (upgrade != null && ranks.TryGetValue(upgrade, out int rank))
            {
                return rank;
            }

            return 0;
        }

        public StatUpgrade GetEquipped(int slot)
        {
            return slot >= 0 && slot < SlotCount ? equipped[slot] : null;
        }

        public bool CanUpgrade(StatUpgrade upgrade)
        {
            return IsInCatalog(upgrade) && upgrade.durationSeconds <= 0f && GetRank(upgrade) < upgrade.maxRank;
        }

        // The shop validates/spends money first. This grants a rank, not a free heal.
        public bool TryUpgrade(StatUpgrade upgrade)
        {
            if (!CanUpgrade(upgrade))
            {
                return false;
            }

            ranks[upgrade] = GetRank(upgrade) + 1;
            StatsChanged?.Invoke();
            return true;
        }

        public bool TryEquip(int slot, StatUpgrade upgrade)
        {
            if (game == null || game.Playing || slot < 0 || slot >= SlotCount || GetRank(upgrade) == 0)
            {
                return false;
            }

            for (int index = 0; index < SlotCount; index++)
            {
                if (index != slot && equipped[index] == upgrade)
                {
                    return false;
                }
            }

            equipped[slot] = upgrade;
            StatsChanged?.Invoke();
            return true;
        }

        public bool TryUnequip(int slot)
        {
            if (game == null || game.Playing || slot < 0 || slot >= SlotCount)
            {
                return false;
            }

            equipped[slot] = null;
            StatsChanged?.Invoke();
            return true;
        }

        public bool TryApplyPowerUp(StatUpgrade upgrade)
        {
            if (!IsInCatalog(upgrade) || upgrade.durationSeconds <= 0f || game == null
                || (game.State != RoundState.Playing && game.State != RoundState.Paused))
            {
                return false;
            }

            // Picking up the same buff refreshes its time instead of stacking forever.
            powerUps[upgrade] = Time.time + upgrade.durationSeconds;
            StatsChanged?.Invoke();
            return true;
        }

        public float PowerUpRemaining(StatUpgrade upgrade)
        {
            if (upgrade != null && powerUps.TryGetValue(upgrade, out float expires))
            {
                return Mathf.Max(0f, expires - Time.time);
            }

            return 0f;
        }

        private float Bonus(PlayerStat stat)
        {
            float result = experience == null ? 0f : experience.Bonus(stat);

            if (equipped != null)
            {
                foreach (StatUpgrade upgrade in equipped)
                {
                    if (upgrade != null && upgrade.stat == stat)
                    {
                        result += upgrade.amountPerRank * GetRank(upgrade);
                    }
                }
            }

            foreach (KeyValuePair<StatUpgrade, float> active in powerUps)
            {
                if (active.Key.stat == stat && active.Value > Time.time)
                {
                    result += active.Key.amountPerRank;
                }
            }

            return result;
        }

        private void Update()
        {
            if (game == null || !game.Playing || baseStats == null)
            {
                return;
            }

            expired.Clear();

            foreach (KeyValuePair<StatUpgrade, float> active in powerUps)
            {
                if (Time.time >= active.Value)
                {
                    expired.Add(active.Key);
                }
            }

            foreach (StatUpgrade upgrade in expired)
            {
                powerUps.Remove(upgrade);
            }

            if (expired.Count > 0)
            {
                StatsChanged?.Invoke();
            }

            if (player.Health >= MaximumHealth)
            {
                healingProgress = 0f;
                return;
            }

            if (Time.time < regenerationStartsAt)
            {
                return;
            }

            healingProgress += HealthPerSecond * Time.deltaTime;
            int amount = Mathf.FloorToInt(healingProgress);

            if (amount > 0)
            {
                player.Heal(amount);
                healingProgress -= amount;
            }
        }

        public void ResetForNewRun()
        {
            if (experience != null)
            {
                experience.ResetForNewRun();
            }

            regenerationStartsAt = 0f;
            ranks.Clear();
            powerUps.Clear();
            healingProgress = 0f;
            int count = startingSupportSlots == null ? 0 : startingSupportSlots.Length;
            equipped = new StatUpgrade[count];

            for (int slot = 0; slot < count; slot++)
            {
                StatUpgrade upgrade = startingSupportSlots[slot];

                if (IsInCatalog(upgrade) && upgrade.durationSeconds <= 0f && !ranks.ContainsKey(upgrade))
                {
                    ranks.Add(upgrade, 1);
                    equipped[slot] = upgrade;
                }
            }

            StatsChanged?.Invoke();
        }

        private bool IsInCatalog(StatUpgrade upgrade)
        {
            return upgrade != null && !string.IsNullOrWhiteSpace(upgrade.upgradeId)
                && catalog != null && Array.IndexOf(catalog, upgrade) >= 0;
        }

        private void OnRoundStateChanged(RoundState state)
        {
            if (state != RoundState.Playing && state != RoundState.Paused)
            {
                powerUps.Clear();
                healingProgress = 0f;
                StatsChanged?.Invoke();
            }
        }

        private void OnDestroy()
        {
            if (game != null)
            {
                game.StateChanged -= OnRoundStateChanged;
            }
        }
    }
}
