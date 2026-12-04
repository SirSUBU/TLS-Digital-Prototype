using System;
using System.Collections.Generic;
using Talos.Enemies;
using Talos.Prototype;
using UnityEngine;

namespace Talos.Abilities
{
    // Shared movement and collision for the three ability projectiles. Prefabs hold
    // the artwork; AbilityDefinition assets hold the damage, speed and piercing.
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class AbilityProjectile : MonoBehaviour
    {
        [Header("Animation")]
        public Sprite[] frames;
        [Min(1f)]
        public float framesPerSecond = 15f;

        [Header("Collision")]
        [Min(0.01f)]
        public float hitRadius = 0.15f;
        [Tooltip("Layer 8 is the prototype arena wall layer.")]
        public LayerMask wallLayers = 1 << 8;

        private SpriteRenderer spriteRenderer;
        private PrototypeGame game;
        private AbilityDefinition ability;
        private Vector2 direction;
        private float age;
        private bool launched;
        private bool finished;

        // A piercing shot must not damage the same enemy on every physics step.
        private readonly HashSet<PrototypeEnemyHealth> hitEnemies = new HashSet<PrototypeEnemyHealth>();

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        // Called immediately after instantiating the prefab. A prefab placed in
        // Scene view stays still until someone launches it.
        public void Launch(PrototypeGame owner, AbilityDefinition settings, Vector2 heading)
        {
            game = owner;
            ability = settings;
            direction = heading.normalized;
            launched = true;

            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }

        private void Update()
        {
            if (!launched || finished)
            {
                return;
            }

            if (game == null || (game.State != RoundState.Playing && game.State != RoundState.Paused))
            {
                Finish();
                return;
            }

            // Both lifetime and animation freeze while the round is paused.
            if (!game.Playing)
            {
                return;
            }

            age += Time.deltaTime;

            if (frames != null && frames.Length > 0)
            {
                int frame = (int)(age * framesPerSecond) % frames.Length;
                spriteRenderer.sprite = frames[frame];
            }

            if (age >= ability.projectileLifetime)
            {
                Finish();
            }
        }

        private void FixedUpdate()
        {
            if (!launched || finished || game == null || !game.Playing)
            {
                return;
            }

            float distance = ability.projectileSpeed * Time.fixedDeltaTime;
            RaycastHit2D[] hits = Physics2D.CircleCastAll(transform.position, hitRadius, direction, distance);

            // Process nearby hits first. Otherwise a shot could damage an enemy
            // behind a wall before noticing the wall itself.
            Array.Sort(hits, CompareDistance);

            foreach (RaycastHit2D hit in hits)
            {
                if (hit.collider == null)
                {
                    continue;
                }

                int layer = hit.collider.gameObject.layer;

                if ((wallLayers.value & (1 << layer)) != 0)
                {
                    Finish();
                    return;
                }

                PrototypeEnemyHealth health = hit.collider.GetComponentInParent<PrototypeEnemyHealth>();
                EnemyAgent enemy = hit.collider.GetComponentInParent<EnemyAgent>();

                if (health == null || enemy == null || enemy.IsDefeated || hitEnemies.Contains(health))
                {
                    continue;
                }

                // Reuse the existing damage component. Uzziel's AI still owns
                // enemy death, animations and the spawner's defeat notification.
                hitEnemies.Add(health);
                health.Damage(game.Player.AttackDamage(ability.damage));

                if (hitEnemies.Count >= ability.enemiesPerProjectile)
                {
                    Finish();
                    return;
                }
            }

            transform.position += (Vector3)(direction * distance);
        }

        private static int CompareDistance(RaycastHit2D first, RaycastHit2D second)
        {
            return first.distance.CompareTo(second.distance);
        }

        private void Finish()
        {
            finished = true;
            Destroy(gameObject);
        }

        // Select a projectile prefab to see the collision radius in Scene view.
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, hitRadius);
        }
    }
}
