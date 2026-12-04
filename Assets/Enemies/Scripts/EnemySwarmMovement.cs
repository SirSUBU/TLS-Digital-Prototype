using UnityEngine;

namespace Talos.Enemies
{
    // Kept disabled on the prefab. The spawner enables it only for a crossing
    // swarm; ordinary copies keep their usual movement and attacks.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyAgent), typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public class EnemySwarmMovement : MonoBehaviour
    {
        public bool Crossed { get; private set; }

        private EnemyAgent enemy;
        private Rigidbody2D body;
        private CircleCollider2D hitbox;
        private Vector2 heading;
        private Vector2 destination;
        private bool hasHitPlayer;

        private void Awake()
        {
            enemy = GetComponent<EnemyAgent>();
            body = GetComponent<Rigidbody2D>();
            hitbox = GetComponent<CircleCollider2D>();
        }

        public void Configure(Vector2 direction, Vector2 end)
        {
            heading = direction.normalized;
            destination = end;
            Crossed = false;
            hasHitPlayer = false;
            hitbox.isTrigger = true;
            body.bodyType = RigidbodyType2D.Kinematic;
            enabled = true;
        }

        private void FixedUpdate()
        {
            EnemyTarget target = enemy.Target;
            if (enemy.IsDefeated || target == null || !target.IsTargetable || Crossed)
            {
                body.linearVelocity = Vector2.zero;
                return;
            }

            float remaining = Vector2.Dot(destination - body.position, heading);
            if (remaining <= 0.02f)
            {
                Crossed = true;
                body.linearVelocity = Vector2.zero;
                return;
            }

            float travel = Mathf.Min(enemy.moveSpeed * Time.fixedDeltaTime, remaining);
            if (!hasHitPlayer)
            {
                CheckContact(target, travel);
            }

            // A contact callback can end the round and despawn this enemy.
            if (!enemy.IsDefeated)
            {
                body.linearVelocity = heading * (travel / Time.fixedDeltaTime);
            }
        }

        private void CheckContact(EnemyTarget target, float travel)
        {
            Vector2 center = transform.TransformPoint(hitbox.offset);
            Vector3 scale = transform.lossyScale;
            float radius = hitbox.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
            foreach (RaycastHit2D hit in Physics2D.CircleCastAll(center, radius, heading, travel))
            {
                if (hit.collider != null && hit.collider.GetComponentInParent<EnemyTarget>() == target)
                {
                    hasHitPlayer = true;
                    target.RequestHit(EnemyKind.Melee, enemy, hit.point);
                    return;
                }
            }
        }
    }
}
