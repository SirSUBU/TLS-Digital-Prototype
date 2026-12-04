using System.Collections.Generic;
using Talos.Enemies;
using Talos.Prototype;
using UnityEngine;

namespace Talos.Abilities
{
    // One orbiting orb. PlayerPassiveAbilities creates the number set on its asset.
    [RequireComponent(typeof(SpriteRenderer))]
    public class OrbitingProjectile : MonoBehaviour
    {
        public Sprite[] frames;
        public float framesPerSecond = 15f;
        public float hitRadius = 0.18f;
        public LayerMask wallLayers = 1 << 8;

        private PrototypeGame game;
        private Transform owner;
        private AbilityDefinition settings;
        private SpriteRenderer artwork;
        private float angle;
        private Vector2 previousPosition;
        private bool initialized;

        // Each orb can hit an enemy again after a delay, not every physics frame.
        private readonly Dictionary<PrototypeEnemyHealth, float> nextHitTime = new Dictionary<PrototypeEnemyHealth, float>();

        public void Initialize(PrototypeGame run, Transform player, AbilityDefinition ability, float startingAngle)
        {
            game = run;
            owner = player;
            settings = ability;
            angle = startingAngle;
            artwork = GetComponent<SpriteRenderer>();
            transform.position = GetOrbitPosition();
            previousPosition = transform.position;
            initialized = true;
        }

        private Vector2 GetOrbitPosition()
        {
            float radians = angle * Mathf.Deg2Rad;
            Vector2 offset = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
            return (Vector2)owner.position + offset * settings.orbitRadius;
        }

        private void FixedUpdate()
        {
            if (!initialized || game == null || !game.Playing || owner == null)
            {
                return;
            }

            angle = (angle + settings.orbitSpeed * Time.fixedDeltaTime) % 360f;
            Vector2 position = GetOrbitPosition();
            transform.position = position;

            // Do not reach through arena walls when the player stands beside one.
            bool blocked = Physics2D.Linecast(owner.position, position, wallLayers).collider != null;
            artwork.enabled = !blocked;

            if (!blocked)
            {
                CheckHits(previousPosition, position);
            }

            previousPosition = position;

            if (frames != null && frames.Length > 0)
            {
                int frame = (int)(Time.time * framesPerSecond) % frames.Length;
                artwork.sprite = frames[frame];
            }
        }

        private void CheckHits(Vector2 from, Vector2 to)
        {
            Vector2 travel = to - from;
            RaycastHit2D[] hits = Physics2D.CircleCastAll(from, hitRadius, travel.normalized, travel.magnitude);

            foreach (RaycastHit2D hit in hits)
            {
                if (hit.collider == null)
                {
                    continue;
                }

                PrototypeEnemyHealth health = hit.collider.GetComponentInParent<PrototypeEnemyHealth>();
                EnemyAgent enemy = hit.collider.GetComponentInParent<EnemyAgent>();

                if (health == null || enemy == null || enemy.IsDefeated)
                {
                    continue;
                }

                if (nextHitTime.TryGetValue(health, out float readyAt) && Time.time < readyAt)
                {
                    continue;
                }

                float interval = settings.orbitHitInterval;

                if (game.Player.stats != null)
                {
                    interval = game.Player.stats.ProcInterval(interval);
                }

                nextHitTime[health] = Time.time + Mathf.Max(0.01f, interval);
                health.Damage(game.Player.AttackDamage(settings.damage));
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(transform.position, hitRadius);
        }
    }
}
