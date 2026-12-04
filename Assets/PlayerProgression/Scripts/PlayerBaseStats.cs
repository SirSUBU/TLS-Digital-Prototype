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
        public int incomingHitDamage = 6;
        [Min(0f)]
        public float hitInvulnerability = 0.7f;
        [Range(0f, 0.9f)]
        public float maximumDamageReduction = 0.75f;

        [Header("Recovery")]
        [Min(0f)]
        public float healthPerSecond = 0.5f;
        [Min(0f)]
        public float regenerationDelay = 4f;

        [Header("Incoming damage over active run time")]
        [Tooltip("Time in seconds -> damage multiplier. The opening stays flat for 90 seconds.")]
        public AnimationCurve incomingDamageScale = AnimationCurve.Linear(90f, 1f, 300f, 1.5f);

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
