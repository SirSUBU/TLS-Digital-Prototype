using System;
using Talos.Enemies;
using Talos.Prototype;
using UnityEngine;

namespace Talos.Abilities
{
    // Keeps the current run's scrap. The shop can read Balance and call TrySpend;
    // it does not need to know how enemies award money.
    [DisallowMultipleComponent]
    public sealed class PlayerWallet : MonoBehaviour
    {
        public PrototypeGame game;

        [Header("Starting values - change these in the Inspector")]
        [Min(0)]
        public int startingScrap;
        [Min(0)]
        public int scrapPerKill = 10;

        public int Balance { get; private set; }
        public event Action<int> BalanceChanged;
        public event Action<int> ScrapEarned;

        private RoundState previousState;

        private void Start()
        {
            if (game == null || game.Spawner == null)
            {
                Debug.LogError("Assign Game Manager on Player Wallet.", this);
                enabled = false;
                return;
            }

            previousState = game.State;
            game.Spawner.EnemyDefeated += OnEnemyDefeated;
            game.StateChanged += OnRoundStateChanged;
            ResetForNewRun();
        }

        private void OnEnemyDefeated(EnemyAgent enemy)
        {
            // The spawner sends this once for a real defeat. Removing enemies
            // during retry or cleanup does not send this event.
            if (game.Playing)
            {
                AddScrap(scrapPerKill);
            }
        }

        // Future scrap pickups or rewards can use this same entry point.
        public void AddScrap(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            int accepted = (int)Math.Min(amount, (long)int.MaxValue - Balance);
            Balance += accepted;
            BalanceChanged?.Invoke(Balance);
            ScrapEarned?.Invoke(accepted);
        }

        public bool CanAfford(int price)
        {
            return price >= 0 && Balance >= price;
        }

        // Always check the return value before granting the purchased item.
        public bool TrySpend(int price)
        {
            if (!CanAfford(price))
            {
                return false;
            }

            Balance -= price;
            BalanceChanged?.Invoke(Balance);
            return true;
        }

        public void ResetForNewRun()
        {
            Balance = Mathf.Max(0, startingScrap);
            BalanceChanged?.Invoke(Balance);
        }

        private void OnRoundStateChanged(RoundState state)
        {
            bool newRun = previousState == RoundState.Ready ||
                previousState == RoundState.Victory || previousState == RoundState.Defeat;

            if (state == RoundState.Playing && newRun)
            {
                ResetForNewRun();
            }

            previousState = state;
        }

        private void OnDestroy()
        {
            if (game != null)
            {
                game.StateChanged -= OnRoundStateChanged;

                if (game.Spawner != null)
                {
                    game.Spawner.EnemyDefeated -= OnEnemyDefeated;
                }
            }
        }
    }
}
