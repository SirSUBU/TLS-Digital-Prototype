using UnityEngine;
using Talos.Enemies;

namespace Talos.Prototype
{
    // Adds hit points to an enemy while keeping Uzziel's existing death behavior.
    public sealed class PrototypeEnemyHealth : MonoBehaviour
    {
        // Keep fractional damage so small bonuses are not rounded away.
        public float Remaining { get; private set; }

        private EnemyAgent enemy;
        private SpriteRenderer spriteRenderer;
        private float flashEndTime;
        private int maximum;
        [Tooltip("Optional saved health bar. Leave empty for enemies without one.")]
        public EnemyHealthBar healthBar;
        // Game Manager calls this after an enemy spawns. Save its EnemyAgent
        // so reaching zero health can use the existing death behavior.
        public void Initialize(EnemyAgent owner, int health)
        {
            enemy = owner;
            Remaining = health;
            spriteRenderer = GetComponent<SpriteRenderer>();
            maximum = Mathf.Max(1, health);
            if (healthBar != null)
            {
                healthBar.SetHealth(Remaining, maximum);
            }
        }

        // Subtract damage and briefly tint the sprite. Let EnemyAgent.Defeat notify
        // the spawner and play the death animation instead of deleting it here.
        public void Damage(float amount)
        {
            if (enemy == null || enemy.IsDefeated || amount <= 0)
            {
                return;
            }

            Remaining = Mathf.Max(0, Remaining - amount);
            flashEndTime = Time.time + 0.09f;
            if (healthBar != null)
            {
                healthBar.SetHealth(Remaining, maximum);
            }

            // Defeat also notifies the spawner and plays the enemy death animation.
            if (Remaining == 0)
            {
                enemy.Defeat();
            }
        }

        // Return the sprite to its normal color when the hit flash has finished.
        private void Update()
        {
            if (spriteRenderer == null)
            {
                return;
            }

            spriteRenderer.color = Time.time < flashEndTime ? new Color(1f, 0.45f, 0.45f) : Color.white;
        }
    }
}
