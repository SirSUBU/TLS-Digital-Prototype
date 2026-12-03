using System;
using UnityEngine;

namespace Talos.Enemies
{
    [DisallowMultipleComponent]
    public sealed class EnemyProjectile : MonoBehaviour
    {
        [Min(0.1f)]
        public float speed = 9f;
        [Min(0.1f)]
        public float lifetime = 4f;
        [Min(0.01f)]
        public float hitRadius = 0.09f;
        public float spriteAngleOffset = 0f;
        // Set this mask to the team's wall layer when the actual arena exists.
        public LayerMask blockingLayers;
        private EnemyAgent source;
        private EnemyKind kind = EnemyKind.Ranged;
        private EnemyTarget target;
        private Vector2 direction;
        private float remaining;
        private bool launched;
        private bool spent;
        public event Action<EnemyProjectile> Removed;

        public void Despawn()
        {
            spent = true;
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            Removed?.Invoke(this);
        }

        public void Launch(EnemyAgent shooter, EnemyTarget newTarget, Vector2 heading)
        {
            source = shooter;
            if (shooter != null)
            {
                kind = shooter.Kind;
            }

            target = newTarget;
            direction = heading.sqrMagnitude > 0f ? heading.normalized : Vector2.right;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + spriteAngleOffset);
            remaining = lifetime;
            launched = true;
        }

        private void FixedUpdate()
        {
            if (!launched || spent)
            {
                return;
            }

            float dt = Mathf.Min(Time.fixedDeltaTime, remaining);
            Vector2 origin = transform.position;
            float distance = speed * dt;
            // Swept cast avoids tunneling through the player at high speeds.
            RaycastHit2D[] hits = Physics2D.CircleCastAll(origin, hitRadius, direction, distance);
            Collider2D closest = null;
            float closestDistance = float.PositiveInfinity;
            foreach (RaycastHit2D hit in hits)
            {
                Collider2D c = hit.collider;
                if (c == null || (source != null && c.transform.IsChildOf(source.transform)))
                {
                    continue;
                }

                bool isTarget = target != null && c.GetComponentInParent<EnemyTarget>() == target;
                bool isWall = (blockingLayers.value & (1 << c.gameObject.layer)) != 0;
                if (!isTarget && !isWall)
                {
                    continue;
                }

                if (hit.distance < closestDistance)
                {
                    closest = c;
                    closestDistance = hit.distance;
                }
            }

            if (closest != null)
            {
                spent = true;
                EnemyTarget hitTarget = closest.GetComponentInParent<EnemyTarget>();
                if (target != null && hitTarget == target)
                {
                    target.RequestHit(kind, source, origin + direction * closestDistance);
                }

                Destroy(gameObject);
                return;
            }

            transform.position = origin + direction * distance;
            remaining -= dt;
            if (remaining <= 0f)
            {
                spent = true;
                Destroy(gameObject);
            }
        }
    }
}
