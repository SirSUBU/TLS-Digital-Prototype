using UnityEngine;

namespace Talos.Progression
{
    public enum PlayerStat
    {
        MaxHealth,
        FireRate,
        ProcRate,
        DamageReduction,
        HealthPerSecond,
        AttackDamage
    }

    [CreateAssetMenu(menuName = "Talos/Stat Upgrade", fileName = "New Upgrade")]
    public class StatUpgrade : ScriptableObject
    {
        public string upgradeId;
        public string displayName;
        [TextArea]
        public string description;
        public Sprite icon;
        public PlayerStat stat;
        [Tooltip("Added per rank. Rates use 0.1 for +10%; damage reduction uses 0.05 for 5%.")]
        public float amountPerRank;
        [Min(1)]
        public int maxRank = 5;
        [Tooltip("Zero means a support-slot item. A positive duration makes this a temporary power-up.")]
        [Min(0f)]
        public float durationSeconds;
    }
}
