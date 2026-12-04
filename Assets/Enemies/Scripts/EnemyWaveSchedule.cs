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
            public int targetAlive = 4;
            [Min(1)]
            public int maxAlive = 6;
            [Min(0.05f)]
            public float spawnInterval = 0.6f;
            public SpawnChoice[] enemies;
        }

        [Header("Endless survival (off preserves old wave behavior)")]
        public bool endlessSurvival;
        public EnemyAgent bossPrefab;
        [Min(0f)] public float groupsStartSeconds = 30f;
        [Range(0f, 1f)] public float commonClusterChance = 0.3f;
        [Range(0f, 1f)] public float miniSwarmChance = 0.4f;
        [Min(0f)] public float populationIncreaseSeconds = 40f;
        [Min(1)] public int earlyThreshold = 10;
        [Min(1)] public int lateThreshold = 20;
        [Min(1f)] public float firstBossSeconds = 120f;
        [Min(1f)] public float bossRespawnSeconds = 120f;
        [Min(1f)] public float replacementIncreaseSeconds = 60f;
        public int ReplacementCount(float seconds, int survivors)
        {
            int threshold = seconds < populationIncreaseSeconds ? earlyThreshold : lateThreshold;
            if (survivors > threshold) return 1;
            return seconds < firstBossSeconds ? 2 : 3 + Mathf.FloorToInt(
                (seconds - firstBossSeconds) / Mathf.Max(1f, replacementIncreaseSeconds));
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
                if (phase != null && elapsed >= phase.startSeconds && (result == null || phase.startSeconds > result.startSeconds))
                {
                    result = phase;
                }
            }

            return result;
        }
    }
}
