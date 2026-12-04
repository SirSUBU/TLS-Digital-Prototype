using UnityEngine;
using Talos.Enemies;

namespace Talos.Prototype
{
    // A player bullet travels until it hits an enemy, a wall, or its lifetime ends.
    public sealed class PrototypeProjectile : MonoBehaviour
    {
        private PrototypeGame game;
        private Vector2 direction;
        private float remainingLifetime = 1.2f;
        private bool spent;

        // Create one bullet and give it the correct sprite and travel direction.
        // The player calls this once per pellet, including shotgun and burst shots.
        public static PrototypeProjectile Spawn(PrototypeGame game, Vector2 position, Vector2 heading)
        {
            var bulletObject = new GameObject("Player bolt");
            bulletObject.transform.position = position;
            bulletObject.transform.rotation = Quaternion.Euler(0,
                0,
                Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg);
            bulletObject.transform.localScale = new Vector3(2.5f, 1.5f, 1);

            // Set up the visible bullet before adding its movement script.
            var renderer = bulletObject.AddComponent<SpriteRenderer>();
            renderer.sprite = game.config.bullet;
            renderer.sharedMaterial = game.config.spriteMaterial;
            renderer.sortingOrder = 16;

            var bullet = bulletObject.AddComponent<PrototypeProjectile>();
            bullet.game = game;
            bullet.direction = heading.normalized;

            return bullet;
        }

        // Check the distance the bullet will travel this physics step. Damage only
        // the closest valid hit, then remove the bullet so it cannot hit twice.
        private void FixedUpdate()
        {
            if (spent)
            {
                return;
            }

            if (game == null || (!game.Playing && game.State != RoundState.Paused))
            {
                Destroy(gameObject);
                return;
            }

            if (!game.Playing)
            {
                return;
            }

            float distance = 22 * Time.fixedDeltaTime;
            RaycastHit2D closestHit = default;
            float closestDistance = float.PositiveInfinity;

            // Check the whole distance traveled this physics step so fast
            // bullets cannot skip through a small enemy between frames.
            foreach (var hit in Physics2D.CircleCastAll(transform.position, 0.075f, direction, distance))
            {
                if (hit.collider == null)
                {
                    continue;
                }

                var enemy = hit.collider.GetComponentInParent<EnemyAgent>();
                bool hitEnemy = enemy != null && !enemy.IsDefeated;
                // Layer 8 is assigned to the arena walls in the scene.
                bool hitWall = hit.collider.gameObject.layer == 8;

                if ((hitEnemy || hitWall) && hit.distance < closestDistance)
                {
                    closestHit = hit;
                    closestDistance = hit.distance;
                }
            }

            if (closestHit.collider != null)
            {
                spent = true;
                var health = closestHit.collider.GetComponentInParent<PrototypeEnemyHealth>();

                if (health != null)
                {
                    health.Damage(game.Player.AttackDamage(1));
                }

                PrototypeEffect.Flash(closestHit.point,
                    game.config.bullet,
                    game.config.spriteMaterial,
                    new Color(0.5f, 1f, 1f),
                    0.12f,
                    3f);
                Destroy(gameObject);
                return;
            }

            transform.position += (Vector3)(direction * distance);
            remainingLifetime -= Time.fixedDeltaTime;

            if (remainingLifetime <= 0)
            {
                Destroy(gameObject);
            }
        }
    }
}
