using UnityEngine;

namespace Talos.Progression
{
    [CreateAssetMenu(menuName = "Talos/Health Drop Settings", fileName = "Health Drops")]
    public class HealthDropSettings : ScriptableObject
    {
        [Header("Pickups across the arena")]
        [Min(0)]
        public int startingPickups = 2;
        [Min(1)]
        public int maximumPickups = 5;
        [Min(1f)]
        public float spawnInterval = 25f;
        [Range(0f, 1f)]
        public float enemyDropChance = 0.12f;

        [Header("Placement")]
        [Min(0f)]
        public float minimumPlayerDistance = 3f;
        [Min(0.1f)]
        public float maximumPlayerDistance = 12f;
        [Min(0f)]
        public float arenaPadding = 1.5f;
        [Min(0.1f)]
        public float clearanceRadius = 0.5f;
        [Min(0.1f)]
        public float pickupSpacing = 1.5f;
        [Min(1)]
        public int placementAttempts = 30;
    }
}
