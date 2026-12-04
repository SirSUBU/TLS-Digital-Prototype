using System;
using UnityEngine;

namespace Talos.Enemies
{
    [CreateAssetMenu(menuName = "Talos/Enemy Wave Schedule", fileName = "Enemy Waves")]
    public class EnemyWaveSchedule : ScriptableObject
    {
        [Serializable]
        public class SpawnChoice
        {
            public EnemyAgent prefab;
            [Min(0f)]
            public float weight = 1f;
        }

        [Serializable]
        public class Phase
        {
            public string name;
            [Min(0f)]
            public float startSeconds;
            [Min(1)]
            [Tooltip("Used only when Endless Survival is off.")]
            public int targetAlive = 4;
            [Min(1)]
            [Tooltip("Used only when Endless Survival is off.")]
            public int maxAlive = 6;
            [Min(0.05f)]
            public float spawnInterval = 0.6f;
            public SpawnChoice[] enemies;
        }

        public enum Formation
        {
            Cluster,
            CrossingSwarm
        }

        [Serializable]
        public class GroupRule
        {
            public EnemyAgent prefab;
            public Formation formation;
            [Range(0f, 1f)]
            public float chance = 0.3f;
            [Min(1)]
            public int minimumCount = 6;
            [Min(1)]
            public int maximumCount = 7;
        }

        [Header("Endless survival")]
        public bool endlessSurvival;
        [Min(0f)]
        public float groupsStartSeconds = 30f;
        public GroupRule[] groups;
        [Header("Regular enemy population")]
        [Tooltip("Refill ordinary enemies if swarms leave the field empty. Does not roll groups.")]
        [Min(1)]
        public int minimumRegularEnemies = 4;
        [Min(0f)]
        public float populationIncreaseSeconds = 40f;
        [Min(1)]
        public int earlyThreshold = 10;
        [Min(1)]
        public int lateThreshold = 20;
        [Min(1)]
        public int earlyReplacementCount = 2;
        [Min(1)]
        public int lateReplacementCount = 3;
        [Min(0f)]
        public float replacementChangeSeconds = 120f;
        [Header("Boss encounter")]
        public EnemyAgent bossPrefab;
        [Min(1f)]
        public float firstBossSeconds = 120f;
        public bool repeatBoss;
        [Min(1f)]
        public float bossRespawnSeconds = 120f;
        [Min(0f)]
        public float bossSpawnPadding = 3.4f;
        [Min(0.1f)]
        public float bossSpawnRadius = 1.2f;
        [Header("Cluster placement")]
        [Min(0.1f)]
        public float clusterSpacing = 1.4f;
        [Min(1)]
        public int clusterPlacementAttempts = 20;
        [Header("Crossing swarm formation")]
        [Min(0.1f)]
        public float swarmEdgeMargin = 5f;
        [Min(0f)]
        public float swarmSideInset = 2f;
        [Min(1)]
        public int swarmColumns = 5;
        [Min(0.1f)]
        public float swarmColumnSpacing = 0.65f;
        [Min(0.1f)]
        public float swarmRowSpacing = 0.7f;
        [Min(0.1f)]
        public float swarmVisibilitySize = 1.5f;

        public int ReplacementCount(float seconds, int survivors)
        {
            int threshold = seconds < populationIncreaseSeconds ? earlyThreshold : lateThreshold;
            if (survivors > threshold)
            {
                return 1;
            }

            return seconds < replacementChangeSeconds ? earlyReplacementCount : lateReplacementCount;
        }

        public GroupRule FindGroup(EnemyAgent prefab)
        {
            if (groups != null)
            {
                foreach (GroupRule group in groups)
                {
                    if (group != null && group.prefab == prefab)
                    {
                        return group;
                    }
                }
            }

            return null;
        }

        public Phase[] phases;
        // Select by time rather than list position, so reordering Inspector rows
        // does not accidentally change when a phase begins.
        public Phase GetPhase(float elapsed)
        {
            Phase result = null;
            if (phases == null)
            {
                return null;
            }

            foreach (Phase phase in phases)
            {
                if (phase != null
                    && elapsed >= phase.startSeconds
                    && (result == null
                    || phase.startSeconds > result.startSeconds))
                {
                    result = phase;
                }
            }

            return result;
        }
    }
}
