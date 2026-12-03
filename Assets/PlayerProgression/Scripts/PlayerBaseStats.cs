using UnityEngine;

namespace Talos.Progression
{
    [CreateAssetMenu(menuName = "Talos/Player Base Stats", fileName = "Player Base Stats")]
    public class PlayerBaseStats : ScriptableObject
    {
        [Header("Health and defense")]
        [Min(1)]
        public int maxHealth = 60;
        [Min(1)]
        public int incomingHitDamage = 10;
        [Min(0f)]
        public float hitInvulnerability = 0.7f;
        [Range(0f, 0.9f)]
        public float maximumDamageReduction = 0.75f;

        [Header("Movement")]
        public float moveSpeed = 5.4f;
        public float dashSpeed = 17f;
        public float dashDuration = 0.18f;
        public float dashCooldown = 2.6f;

        [Header("Attack rates (1 means normal speed)")]
        [Min(0.1f)]
        public float fireRate = 1f;
        [Min(0.1f)]
        public float procRate = 1f;
        [Min(1f)]
        public float maximumRate = 2.5f;
        [Min(0.01f)]
        public float minimumAttackInterval = 0.05f;
    }
}
