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
                if (phase != null && elapsed >= phase.startSeconds
                    && (result == null || phase.startSeconds > result.startSeconds))
                {
                    result = phase;
                }
            }

            return result;
        }
    }
}
