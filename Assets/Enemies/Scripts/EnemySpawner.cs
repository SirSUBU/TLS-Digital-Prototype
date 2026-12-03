using System;
using System.Collections.Generic;
using UnityEngine;

namespace Talos.Enemies
{
    [DefaultExecutionOrder(100)]
    public sealed class EnemySpawner : MonoBehaviour
    {
        [Header("Optional timed waves")]
        public EnemyWaveSchedule waveSchedule;

        public string CurrentPhaseName
        {
            get
            {
                return phase == null ? "Legacy spawning" : phase.name;
            }
        }

        private EnemyWaveSchedule.Phase phase;
        private float roundStartTime;
        private readonly Queue<EnemyAgent> introductions = new Queue<EnemyAgent>();
        private readonly HashSet<EnemyAgent> introducedTypes = new HashSet<EnemyAgent>();
        [Header("Original prototype settings (used without a schedule)")]
        public EnemyAgent meleePrefab;
        public EnemyAgent rangedPrefab;
        public EnemyAgent flamerPrefab;
        public EnemyAgent miniDronePrefab;
        public EnemyAgent specialWalkerPrefab;
        // New variants collectively occupy 30% of spawns by default; the original
        // melee/ranged ratio applies to the remaining 70%. Missing prefabs are skipped.
        [Range(0f, 1f)]
        public float flamerWeight = 0.10f;
        [Range(0f, 1f)]
        public float miniDroneWeight = 0.12f;
        [Range(0f, 1f)]
        public float specialWalkerWeight = 0.08f;
        public EnemyTarget target;
        public Camera playerCamera;
        public EnemySpawnArea spawnArea;
        public bool startOnPlay = true;
        [Range(0f, 1f)]
        public float rangedProbability = 0.5f;
        [Min(1)]
        public int initialMin = 1;
        [Min(1)]
        public int initialMax = 5;
        [Min(1)]
        public int refillThreshold = 10;
        [Min(1)]
        public int maxAlive = 11;
        [Min(0f)]
        public float minimumPlayerDistance = 3f;
        // Conservative maximum sprite extent (including transparent canvas), adjustable later.
        [Min(0.1f)]
        public float offscreenPadding = 2.1f;
        [Min(0.05f)]
        public float spawnInterval = 0.15f;
        [Min(1)]
        public int placementAttempts = 80;
        [Min(0.1f)]
        public float occupancyRadius = 0.7f;
        public LayerMask blockedSpawnLayers;
        private readonly HashSet<EnemyAgent> alive = new HashSet<EnemyAgent>();
        private readonly HashSet<EnemyAgent> owned = new HashSet<EnemyAgent>();
        private readonly HashSet<EnemyProjectile> shots = new HashSet<EnemyProjectile>();
        private int pending;
        private bool running;
        private float nextAttempt;

        public int AliveCount
        {
            get
            {
                return alive.Count;
            }
        }

        public int PendingCount
        {
            get
            {
                return pending;
            }
        }

        public bool IsRunning
        {
            get
            {
                return running;
            }
        }

        public event Action<EnemyAgent> EnemyDefeated;
        public event Action<EnemyAgent> EnemySpawned;

        private void Start()
        {
            if (startOnPlay)
            {
                BeginRound();
            }
        }

        public void BeginRound()
        {
            if (running)
            {
                return;
            }

            if (meleePrefab == null || rangedPrefab == null || target == null || playerCamera == null || spawnArea == null)
            {
                Debug.LogWarning("[Talos] Spawner needs both prefabs, a target, camera and valid spawn area.", this);
                return;
            }

            running = true;
            roundStartTime = Time.time;
            phase = null;
            introductions.Clear();
            introducedTypes.Clear();
            int min = Mathf.Max(1, initialMin);
            pending = UnityEngine.Random.Range(min, Mathf.Max(min, initialMax) + 1);
            nextAttempt = Time.time;
        }

        private void LateUpdate()
        {
            if (!running || Time.timeScale <= 0f || target == null || !target.IsTargetable)
            {
                return;
            }

            UpdateWavePhase();
            int limit = phase == null ? maxAlive : phase.maxAlive;
            if (pending <= 0 || alive.Count >= limit || Time.time < nextAttempt || playerCamera == null || spawnArea == null)
            {
                return;
            }

            float interval = phase == null ? spawnInterval : phase.spawnInterval;
            nextAttempt = Time.time + Mathf.Max(0.05f, interval);
            if (!TryFindSpawn(out Vector2 location))
            {
                return; // keep queued; never spawn visibly as fallback
            }

            EnemyAgent prefab = ChoosePrefab();
            EnemyAgent agent = Instantiate(prefab, location, Quaternion.identity);
            agent.Initialize(target);
            agent.ConfigureArena(spawnArea.Bounds, blockedSpawnLayers);
            alive.Add(agent);
            owned.Add(agent);
            agent.Defeated += HandleDefeat;
            agent.Removed += HandleRemoval;
            agent.ProjectileLaunched += TrackProjectile;
            pending--;
            EnemySpawned?.Invoke(agent);
        }

        private void UpdateWavePhase()
        {
            if (waveSchedule == null)
            {
                return;
            }

            EnemyWaveSchedule.Phase next = waveSchedule.GetPhase(Time.time - roundStartTime);
            if (next != phase)
            {
                phase = next;
                if (phase != null && phase.enemies != null)
                {
                    // Introduce each newly available type once before random picks.
                    // A low weight can no longer hide a variant for the whole run.
                    foreach (EnemyWaveSchedule.SpawnChoice choice in phase.enemies)
                    {
                        if (choice != null && choice.prefab != null && choice.weight > 0f && introducedTypes.Add(choice.prefab))
                        {
                            introductions.Enqueue(choice.prefab);
                        }
                    }
                }
            }

            if (phase != null)
            {
                int desired = Mathf.Min(phase.targetAlive, phase.maxAlive);
                pending = Mathf.Max(pending, desired - alive.Count, introductions.Count);
            }
        }

        // Weighted random selection, with the original two-enemy behavior unchanged
        // when the new prefabs are not assigned (e.g. the old isolated test scene).
        private EnemyAgent ChoosePrefab()
        {
            if (introductions.Count > 0)
            {
                return introductions.Dequeue();
            }

            if (phase != null && phase.enemies != null)
            {
                float weightTotal = 0f;
                foreach (EnemyWaveSchedule.SpawnChoice choice in phase.enemies)
                {
                    if (choice != null && choice.prefab != null)
                    {
                        weightTotal += Mathf.Max(0f, choice.weight);
                    }
                }

                float pick = UnityEngine.Random.value * weightTotal;
                foreach (EnemyWaveSchedule.SpawnChoice choice in phase.enemies)
                {
                    if (choice == null || choice.prefab == null || choice.weight <= 0f)
                    {
                        continue;
                    }

                    pick -= choice.weight;
                    if (pick <= 0f)
                    {
                        return choice.prefab;
                    }
                }
            }

            float flame = flamerPrefab != null ? flamerWeight : 0f;
            float mini = miniDronePrefab != null ? miniDroneWeight : 0f;
            float walker = specialWalkerPrefab != null ? specialWalkerWeight : 0f;
            float total = flame + mini + walker;
            float roll = UnityEngine.Random.value * Mathf.Max(1f, total);
            if (roll < flame)
            {
                return flamerPrefab;
            }

            if (roll < flame + mini)
            {
                return miniDronePrefab;
            }

            if (roll < total)
            {
                return specialWalkerPrefab;
            }

            return UnityEngine.Random.value < rangedProbability ? rangedPrefab : meleePrefab;
        }

        private bool TryFindSpawn(out Vector2 location)
        {
            Rect bounds = spawnArea.Bounds;
            float pad = offscreenPadding;
            location = default;
            if (bounds.width <= pad * 2 || bounds.height <= pad * 2)
            {
                return false;
            }

            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(playerCamera);
            Vector2 player = target.transform.position;
            for (int i = 0; i < placementAttempts; i++)
            {
                Vector2 p = new Vector2(
                    UnityEngine.Random.Range(bounds.xMin + pad, bounds.xMax - pad),
                    UnityEngine.Random.Range(bounds.yMin + pad, bounds.yMax - pad));
                if ((p - player).sqrMagnitude < minimumPlayerDistance * minimumPlayerDistance)
                {
                    continue;
                }

                Bounds visibleTest = new Bounds(new Vector3(p.x, p.y, 0f), new Vector3(pad * 2f, pad * 2f, 0.1f));
                if (GeometryUtility.TestPlanesAABB(planes, visibleTest))
                {
                    continue;
                }

                bool occupied = false;
                foreach (Collider2D c in Physics2D.OverlapCircleAll(p, occupancyRadius))
                {
                    bool isEnemy = c.GetComponentInParent<EnemyAgent>() != null;
                    bool isPlayer = c.GetComponentInParent<EnemyTarget>() != null;
                    bool isBlockedLayer = (blockedSpawnLayers.value & (1 << c.gameObject.layer)) != 0;
                    if (isEnemy || isPlayer || isBlockedLayer)
                    {
                        occupied = true;
                        break;
                    }
                }

                if (occupied)
                {
                    continue;
                }

                location = p;
                return true;
            }

            return false;
        }

        private void HandleDefeat(EnemyAgent agent)
        {
            if (!alive.Remove(agent) || !running)
            {
                return;
            }

            // Count survivors AFTER the defeat. Requests can wait for an offscreen spot.
            if (phase == null)
            {
                pending += alive.Count < refillThreshold ? 2 : 1;
            }

            EnemyDefeated?.Invoke(agent);
        }

        private void HandleRemoval(EnemyAgent agent)
        {
            alive.Remove(agent);
            owned.Remove(agent);
            agent.Defeated -= HandleDefeat;
            agent.Removed -= HandleRemoval;
            agent.ProjectileLaunched -= TrackProjectile;
        }

        private void TrackProjectile(EnemyProjectile projectile)
        {
            shots.Add(projectile);
            projectile.Removed += RemoveProjectile;
        }

        private void RemoveProjectile(EnemyProjectile projectile)
        {
            shots.Remove(projectile);
            projectile.Removed -= RemoveProjectile;
        }

        public void StopRound()
        {
            running = false;
            pending = 0;
            introductions.Clear();
            introducedTypes.Clear();
            phase = null;
            foreach (EnemyAgent agent in owned)
            {
                if (agent == null)
                {
                    continue;
                }

                agent.Defeated -= HandleDefeat;
                agent.Removed -= HandleRemoval;
                agent.ProjectileLaunched -= TrackProjectile;
                agent.Despawn();
            }

            owned.Clear();
            alive.Clear();
            foreach (EnemyProjectile shot in shots)
            {
                if (shot == null)
                {
                    continue;
                }

                shot.Removed -= RemoveProjectile;
                shot.Despawn();
            }

            shots.Clear();
        }

        private void OnDestroy()
        {
            StopRound();
        }
    }
}
