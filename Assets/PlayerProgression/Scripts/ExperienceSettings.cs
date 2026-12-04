using System;
using UnityEngine;

namespace Talos.Progression
{
    [CreateAssetMenu(menuName = "Talos/Experience Settings", fileName = "Experience Settings")]
    public class ExperienceSettings : ScriptableObject
    {
        [Serializable]
        public class LevelBonus
        {
            public PlayerStat stat;
            public float amountPerLevel;
            [Min(1)]
            [Tooltip("Grant this bonus after this many level-ups.")]
            public int everyLevels = 1;
        }

        [Header("Experience needed for each level")]
        [Min(1)]
        public int firstLevelExperience = 20;
        [Min(0)]
        public int extraExperiencePerLevel = 15;
        [Min(1)]
        public int maximumLevel = 20;
        [Min(0)]
        public int experiencePerKill = 5;

        [Header("Bonuses for each level gained")]
        public LevelBonus[] bonuses;
        [Min(0)]
        public int healOnLevelUp = 0;

        public int ExperienceNeeded(int currentLevel)
        {
            return Mathf.Max(1, firstLevelExperience + Mathf.Max(0, currentLevel - 1) * extraExperiencePerLevel);
        }
    }
}
