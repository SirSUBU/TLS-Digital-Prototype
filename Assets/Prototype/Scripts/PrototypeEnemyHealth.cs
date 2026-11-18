using UnityEngine;
using Talos.Enemies;

namespace Talos.Prototype
{
    // Adds hit points to an enemy while keeping Uzziel's existing death behavior.
    public sealed class PrototypeEnemyHealth : MonoBehaviour
    {
        public int Remaining { get; private set; }

        private EnemyAgent enemy;
        private SpriteRenderer spriteRenderer;
        private float flashEndTime;
        public void Initialize(EnemyAgent owner, int health)
        {
            enemy = owner;
            Remaining = health;
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        public void Damage(int amount)
        {
            if (enemy == null || enemy.IsDefeated || amount <= 0)
                return;
            Remaining = Mathf.Max(0, Remaining - amount);
            flashEndTime = Time.time + .09f;
            // Defeat also notifies the spawner and plays the enemy death animation.
            if (Remaining == 0)
                enemy.Defeat();
        }

        private void Update()
        {
            if (spriteRenderer == null)
                return;
            spriteRenderer.color = Time.time < flashEndTime ? new Color(1f, .45f, .45f) : Color.white;
        }
    }
}
