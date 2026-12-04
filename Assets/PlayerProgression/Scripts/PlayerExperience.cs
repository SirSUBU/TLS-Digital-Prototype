using System;
using Talos.Enemies;
using Talos.Prototype;
using UnityEngine;

namespace Talos.Progression
{
    // XP belongs to this run. It does not spend scrap or occupy a support slot.
    public class PlayerExperience : MonoBehaviour
    {
        public ExperienceSettings settings;
        public int Level { get; private set; } = 1;
        public int Experience { get; private set; }
        public event Action ProgressChanged;

        private PrototypeGame game;
        private PrototypePlayer player;
        private PlayerStats stats;

        public bool AtMaximumLevel
        {
            get
            {
                return settings != null && Level >= settings.maximumLevel;
            }
        }

        public int ExperienceNeeded
        {
            get
            {
                return settings == null ? 1 : settings.ExperienceNeeded(Level);
            }
        }

        public void Initialize(PrototypeGame run, PrototypePlayer owner, PlayerStats playerStats)
        {
            if (game != null)
            {
                game.Spawner.EnemyDefeated -= OnEnemyDefeated;
            }

            game = run;
            player = owner;
            stats = playerStats;
            game.Spawner.EnemyDefeated += OnEnemyDefeated;
        }

        private void OnEnemyDefeated(EnemyAgent enemy)
        {
            if (settings != null)
            {
                GrantExperience(settings.experiencePerKill);
            }
        }

        // Other features can grant XP through this method without changing stats assets.
        public void GrantExperience(int amount)
        {
            if (settings == null || game == null || !game.Playing || amount <= 0 || AtMaximumLevel)
            {
                return;
            }

            Experience += amount;
            int levelsGained = 0;
            while (!AtMaximumLevel && Experience >= ExperienceNeeded)
            {
                Experience -= ExperienceNeeded;
                Level++;
                levelsGained++;
            }

            if (AtMaximumLevel)
            {
                Experience = 0;
            }

            if (levelsGained > 0)
            {
                stats.RefreshStats();
                player.Heal(settings.healOnLevelUp * levelsGained);
            }

            ProgressChanged?.Invoke();
        }

        public float Bonus(PlayerStat stat)
        {
            float amount = 0f;
            if (settings != null && settings.bonuses != null)
            {
                foreach (ExperienceSettings.LevelBonus bonus in settings.bonuses)
                {
                    if (bonus != null && bonus.stat == stat)
                    {
                        // Integer division gives HP (or any bonus) its own level cadence.
                        int grants = (Level - 1) / Mathf.Max(1, bonus.everyLevels);
                        amount += bonus.amountPerLevel * grants;
                    }
                }
            }

            return amount;
        }

        public void ResetForNewRun()
        {
            Level = 1;
            Experience = 0;
            ProgressChanged?.Invoke();
        }

        private void OnDestroy()
        {
            if (game != null)
            {
                game.Spawner.EnemyDefeated -= OnEnemyDefeated;
            }
        }
    }
}
