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
        // Each kill queues one replacement event. A special group substitutes for
        // the entire event; normal events may be fulfilled over several frames.
        private sealed class ReplacementEvent
        {
            public int count;
            public bool allowGroup;
            public EnemyAgent first;
            public int groupSize;
            public bool swarm;
        }

        private readonly Queue<ReplacementEvent> replacements = new Queue<ReplacementEvent>();
        private readonly List<List<EnemyAgent>> swarms = new List<List<EnemyAgent>>();
        private EnemyAgent activeBoss;
        private float nextBossTime;

        private bool Survival
        {
            get
            {
                return waveSchedule != null && waveSchedule.endlessSurvival;
            }
        }

        private float RoundElapsed
        {
            get
            {
                return Time.time - roundStartTime;
            }
        }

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
            replacements.Clear();
            swarms.Clear();
            activeBoss = null;
            if (Survival)
            {
                nextBossTime = waveSchedule.firstBossSeconds;
                replacements.Enqueue(new ReplacementEvent { count = pending });
            }
        }

        private void LateUpdate()
        {
            if (!running || Time.timeScale <= 0f || target == null || !target.IsTargetable)
            {
                return;
            }

            if (Survival)
            {
                UpdateSurvival();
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
            SpawnAgent(prefab, location);
            pending--;
        }

        private EnemyAgent SpawnAgent(EnemyAgent prefab, Vector2 location, Vector2? heading = null, Vector2? end = null)
        {
            EnemyAgent agent = Instantiate(prefab, location, Quaternion.identity);
            agent.Initialize(target);
            agent.ConfigureArena(spawnArea.Bounds, blockedSpawnLayers);
            alive.Add(agent);
            owned.Add(agent);
            agent.Defeated += HandleDefeat;
            agent.Removed += HandleRemoval;
            agent.ProjectileLaunched += TrackProjectile;
            if (heading.HasValue && end.HasValue)
            {
                agent.ConfigureSwarm(heading.Value, end.Value);
            }

            EnemySpawned?.Invoke(agent);
            return agent;
        }

        private void UpdateSurvival()
        {
            phase = waveSchedule.GetPhase(RoundElapsed);
            CleanupSwarms();
            EnsureRegularPopulation();
            // Boss scheduling is independent from ordinary population/queued kills.
            if (activeBoss == null
                && RoundElapsed >= nextBossTime
                && waveSchedule.bossPrefab != null
                && TryFindSpawn(out Vector2 bossLocation, waveSchedule.bossSpawnPadding, waveSchedule.bossSpawnRadius))
            {
                activeBoss = SpawnAgent(waveSchedule.bossPrefab, bossLocation);
                nextBossTime = float.PositiveInfinity;
            }

            if (replacements.Count == 0 || Time.time < nextAttempt)
            {
                return;
            }

            nextAttempt = Time.time + Mathf.Max(0.05f, phase == null ? spawnInterval : phase.spawnInterval);
            ReplacementEvent request = replacements.Peek();
            if (request.first == null)
            {
                request.first = ChoosePrefab();
                if (request.allowGroup && RoundElapsed >= waveSchedule.groupsStartSeconds)
                {
                    EnemyWaveSchedule.GroupRule group = waveSchedule.FindGroup(request.first);
                    if (group != null && UnityEngine.Random.value < group.chance)
                    {
                        int minimum = Mathf.Max(1, group.minimumCount);
                        request.groupSize = UnityEngine.Random.Range(minimum, Mathf.Max(minimum, group.maximumCount) + 1);
                        request.swarm = group.formation == EnemyWaveSchedule.Formation.CrossingSwarm;
                    }
                }
            }

            if (request.groupSize > 0)
            {
                bool completed = request.swarm ? TrySpawnSwarm(request.first, request.groupSize) : TrySpawnCluster(request.first, request.groupSize);
                if (!completed)
                {
                    replacements.Dequeue();
                    replacements.Enqueue(request);
                    return;
                }

                pending -= request.count;
                replacements.Dequeue();
                return;
            }

            if (!TryFindSpawn(out Vector2 location))
            {
                replacements.Dequeue();
                replacements.Enqueue(request);
                return;
            }

            SpawnAgent(request.first, location);
            request.count--;
            pending--;
            request.first = null;
            request.allowGroup = false; // group lottery only once per kill event
            if (request.count == 0)
            {
                replacements.Dequeue();
            }
        }

        // Swarms are temporary hazards. Their departure must not remove the
        // only source of future kill-triggered waves. Refill with ordinary copies.
        private void EnsureRegularPopulation()
        {
            int regularCount = 0;
            foreach (EnemyAgent enemy in alive)
            {
                if (enemy != null && !enemy.IsDefeated && !enemy.IsSwarmMember && enemy != activeBoss)
                {
                    regularCount++;
                }
            }

            // Count guaranteed ordinary spawns already queued, including refills.
            // A blocked group request must not prevent this recovery path.
            foreach (ReplacementEvent request in replacements)
            {
                if (!request.allowGroup && request.groupSize == 0)
                {
                    regularCount += request.count;
                }
            }

            int missing = Mathf.Max(1, waveSchedule.minimumRegularEnemies) - regularCount;
            if (missing > 0)
            {
                replacements.Enqueue(new ReplacementEvent { count = missing, allowGroup = false });
                pending += missing;
            }
        }

        private bool TrySpawnCluster(EnemyAgent prefab, int count)
        {
            // All members must fit before any are instantiated. Keep the whole
            // formation outside the view and don't silently reduce its size.
            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(playerCamera);
            float spacing = Mathf.Max(occupancyRadius * 2f, waveSchedule.clusterSpacing);
            int ringCount = Mathf.Max(1, count - 1);
            float radius = ringCount <= 2 ? spacing
                : Mathf.Max(spacing, spacing / (2f * Mathf.Sin(Mathf.PI / ringCount)));
            for (int attempt = 0; attempt < waveSchedule.clusterPlacementAttempts; attempt++)
            {
                if (!TryFindSpawn(out Vector2 center, offscreenPadding + radius, occupancyRadius))
                {
                    return false;
                }

                List<Vector2> points = new List<Vector2>
                {
                    center
                };
                float angle = UnityEngine.Random.value * Mathf.PI * 2f;
                for (int i = 0; i < count - 1; i++)
                {
                    float a = angle + i * Mathf.PI * 2f / Mathf.Max(1, count - 1);
                    points.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
                }

                bool valid = true;
                foreach (Vector2 point in points)
                {
                    if (!ValidSpawn(point, offscreenPadding, occupancyRadius, planes))
                    {
                        valid = false;
                        break;
                    }
                }

                if (!valid)
                {
                    continue;
                }

                foreach (Vector2 point in points)
                {
                    SpawnAgent(prefab, point);
                }

                return true;
            }

            return false;
        }

        private bool TrySpawnSwarm(EnemyAgent prefab, int count)
        {
            Rect bounds = spawnArea.Bounds;
            // A route is fixed in world space, from one map edge to the opposite.
            // Use an extended entrance/exit so the formation is entirely off camera.
            Vector2 entrance, exit;
            float margin = waveSchedule.swarmEdgeMargin;
            switch (UnityEngine.Random.Range(0, 4))
            {
                case 0:
                    entrance = new Vector2(bounds.xMin - margin, bounds.yMax + margin);
                    exit = new Vector2(bounds.xMax + margin, bounds.yMin - margin);
                    break;
                case 1:
                    entrance = new Vector2(bounds.xMax + margin, bounds.yMax + margin);
                    exit = new Vector2(bounds.xMin - margin, bounds.yMin - margin);
                    break;
                case 2:
                    float y = Mathf.Clamp(target.transform.position.y, bounds.yMin + waveSchedule.swarmSideInset, bounds.yMax - waveSchedule.swarmSideInset);
                    entrance = new Vector2(bounds.xMin - margin, y);
                    exit = new Vector2(bounds.xMax + margin, y);
                    break;
                default:
                    float otherY = Mathf.Clamp(target.transform.position.y, bounds.yMin + waveSchedule.swarmSideInset, bounds.yMax - waveSchedule.swarmSideInset);
                    entrance = new Vector2(bounds.xMax + margin, otherY);
                    exit = new Vector2(bounds.xMin - margin, otherY);
                    break;
            }

            Vector2 heading = (exit - entrance).normalized;
            Vector2 side = new Vector2(-heading.y, heading.x);
            List<EnemyAgent> group = new List<EnemyAgent>();
            for (int i = 0; i < count; i++)
            {
                int columns = Mathf.Max(1, waveSchedule.swarmColumns);
                float column = i % columns - (columns - 1) * 0.5f;
                int row = i / columns;
                Vector2 offset = side * (column * waveSchedule.swarmColumnSpacing) - heading * (row * waveSchedule.swarmRowSpacing);
                group.Add(SpawnAgent(prefab, entrance + offset, heading, exit + offset));
            }

            swarms.Add(group);
            return true;
        }

        private void CleanupSwarms()
        {
            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(playerCamera);
            for (int i = swarms.Count - 1; i >= 0; i--)
            {
                List<EnemyAgent> group = swarms[i];
                bool finished = true;
                foreach (EnemyAgent agent in group)
                {
                    if (agent == null || agent.IsDefeated)
                    {
                        continue;
                    }

                    Bounds box = new Bounds(agent.transform.position, Vector3.one * waveSchedule.swarmVisibilitySize);
                    if (!agent.SwarmCrossed || GeometryUtility.TestPlanesAABB(planes, box))
                    {
                        finished = false;
                        break;
                    }
                }

                if (!finished)
                {
                    continue;
                }

                foreach (EnemyAgent agent in group)
                {
                    if (agent == null || agent.IsDefeated)
                    {
                        continue;
                    }

                    alive.Remove(agent);
                    agent.Despawn();
                }

                swarms.RemoveAt(i);
            }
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
            return TryFindSpawn(out location, offscreenPadding, occupancyRadius);
        }

        private bool TryFindSpawn(out Vector2 location, float pad, float radius)
        {
            Rect bounds = spawnArea.Bounds;
            location = default;
            if (bounds.width <= pad * 2 || bounds.height <= pad * 2)
            {
                return false;
            }

            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(playerCamera);
            for (int i = 0; i < placementAttempts; i++)
            {
                Vector2 p = new Vector2(
                    UnityEngine.Random.Range(bounds.xMin + pad, bounds.xMax - pad),
                    UnityEngine.Random.Range(bounds.yMin + pad, bounds.yMax - pad));
                if (!ValidSpawn(p, pad, radius, planes))
                {
                    continue;
                }

                location = p;
                return true;
            }

            return false;
        }

        private bool ValidSpawn(Vector2 p, float pad, float radius, Plane[] planes)
        {
            Rect bounds = spawnArea.Bounds;
            if (p.x < bounds.xMin + pad || p.x > bounds.xMax - pad || p.y < bounds.yMin + pad || p.y > bounds.yMax - pad)
            {
                return false;
            }

            Vector2 player = target.transform.position;
            if ((p - player).sqrMagnitude < minimumPlayerDistance * minimumPlayerDistance)
            {
                return false;
            }

            Bounds visibleTest = new Bounds(new Vector3(p.x, p.y, 0f), new Vector3(pad * 2f, pad * 2f, 0.1f));
            if (GeometryUtility.TestPlanesAABB(planes, visibleTest))
            {
                return false;
            }

            foreach (Collider2D c in Physics2D.OverlapCircleAll(p, radius))
            {
                if (c.GetComponentInParent<EnemyAgent>() != null
                    || c.GetComponentInParent<EnemyTarget>() != null
                    || (blockedSpawnLayers.value & (1 << c.gameObject.layer)) != 0)
                {
                    return false;
                }
            }

            return true;
        }

        private void HandleDefeat(EnemyAgent agent)
        {
            if (!alive.Remove(agent) || !running)
            {
                return;
            }

            // Count survivors AFTER the defeat. Requests can wait for an offscreen spot.
            if (Survival)
            {
                if (agent == activeBoss)
                {
                    activeBoss = null;
                    nextBossTime = waveSchedule.repeatBoss ? RoundElapsed + waveSchedule.bossRespawnSeconds : float.PositiveInfinity;
                }
                else if (!agent.IsSwarmMember)
                {
                    int count = waveSchedule.ReplacementCount(RoundElapsed, alive.Count);
                    replacements.Enqueue(new ReplacementEvent { count = count, allowGroup = true });
                    pending += count;
                }
            }
            else if (phase == null)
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
            replacements.Clear();
            swarms.Clear();
            activeBoss = null;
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
