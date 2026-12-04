using System.Collections.Generic;
using Talos.Enemies;
using Talos.Prototype;
using UnityEngine;

namespace Talos.Progression
{
    // Saved scene object. All spawned packs stay beneath it in the Hierarchy.
    public class HealthDropSpawner : MonoBehaviour
    {
        public PrototypeGame game;
        public HealthDropSettings settings;
        public HealthPickup pickupPrefab;
        public EnemySpawnArea arena;
        public LayerMask blockedLayers;

        private readonly HashSet<HealthPickup> pickups = new HashSet<HealthPickup>();
        private float nextSpawnTime;

        public int ActiveCount
        {
            get
            {
                return pickups.Count;
            }
        }

        private void Start()
        {
            if (game == null || settings == null || pickupPrefab == null || arena == null)
            {
                Debug.LogError("Assign the game, settings, pickup prefab and arena on Health Drops.", this);
                enabled = false;
                return;
            }

            game.RoundStarted += BeginRound;
            game.StateChanged += OnStateChanged;
            game.Spawner.EnemyDefeated += OnEnemyDefeated;
            if (game.Playing)
            {
                BeginRound();
            }
        }

        private void BeginRound()
        {
            ClearPickups();
            for (int i = 0; i < Mathf.Min(settings.startingPickups, settings.maximumPickups); i++)
            {
                SpawnAcrossArena();
            }

            nextSpawnTime = Time.time + settings.spawnInterval;
        }

        private void Update()
        {
            if (game == null || !game.Playing || Time.time < nextSpawnTime)
            {
                return;
            }

            nextSpawnTime = Time.time + settings.spawnInterval;
            SpawnAcrossArena();
        }

        private void OnEnemyDefeated(EnemyAgent enemy)
        {
            if (game.Playing && Random.value < settings.enemyDropChance)
            {
                TrySpawn(enemy.transform.position);
            }
        }

        private void SpawnAcrossArena()
        {
            if (pickups.Count >= settings.maximumPickups)
            {
                return;
            }

            Vector2 player = game.Player.transform.position;
            for (int attempt = 0; attempt < settings.placementAttempts; attempt++)
            {
                Vector2 direction = Random.insideUnitCircle.normalized;
                float distance = Random.Range(settings.minimumPlayerDistance,
                    Mathf.Max(settings.minimumPlayerDistance, settings.maximumPlayerDistance));
                Vector2 position = player + direction * distance;
                if (TrySpawn(position))
                {
                    return;
                }
            }
        }

        public bool TrySpawn(Vector2 position)
        {
            if (game == null || settings == null || pickupPrefab == null || arena == null
                || !game.Playing || pickups.Count >= settings.maximumPickups)
            {
                return false;
            }

            Rect bounds = arena.Bounds;
            float padding = settings.arenaPadding;
            if (position.x < bounds.xMin + padding || position.x > bounds.xMax - padding
                || position.y < bounds.yMin + padding || position.y > bounds.yMax - padding)
            {
                return false;
            }

            if (Physics2D.OverlapCircle(position, settings.clearanceRadius, blockedLayers) != null)
            {
                return false;
            }

            foreach (HealthPickup pickup in pickups)
            {
                if (pickup != null && Vector2.Distance(position, pickup.transform.position) < settings.pickupSpacing)
                {
                    return false;
                }
            }

            HealthPickup created = Instantiate(pickupPrefab, position, Quaternion.identity, transform);
            created.Initialize(game, blockedLayers);
            created.Removed += RemovePickup;
            pickups.Add(created);
            return true;
        }

        private void RemovePickup(HealthPickup pickup)
        {
            pickups.Remove(pickup);
            pickup.Removed -= RemovePickup;
        }

        private void OnStateChanged(RoundState state)
        {
            if (state != RoundState.Playing && state != RoundState.Paused)
            {
                ClearPickups();
            }
        }

        private void ClearPickups()
        {
            foreach (HealthPickup pickup in pickups)
            {
                if (pickup != null)
                {
                    pickup.Removed -= RemovePickup;
                    Destroy(pickup.gameObject);
                }
            }
            pickups.Clear();
        }

        private void OnDestroy()
        {
            if (game != null)
            {
                game.RoundStarted -= BeginRound;
                game.StateChanged -= OnStateChanged;
                game.Spawner.EnemyDefeated -= OnEnemyDefeated;
            }

            ClearPickups();
        }
    }
}
