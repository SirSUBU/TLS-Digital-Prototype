using UnityEngine;

namespace Talos.Enemies
{
    // Optional component for attacks whose damaging area follows their artwork.
    // It queries overlap instead of adding physical colliders to the flame.
    [RequireComponent(typeof(EnemyAgent), typeof(SpriteRenderer))]
    public class EnemySpriteAttack : MonoBehaviour
    {
        public SpriteAttackHitboxes hitboxes;
        private EnemyAgent enemy;
        private SpriteRenderer artwork;

        private void Awake()
        {
            enemy = GetComponent<EnemyAgent>();
            artwork = GetComponent<SpriteRenderer>();
        }

        // LateUpdate runs after the Animator has selected this frame's sprite.
        private void LateUpdate()
        {
            if (!enemy.CanDealSpriteDamage || hitboxes == null)
            {
                return;
            }

            Sprite sprite = artwork.sprite;
            SpriteAttackHitboxes.Frame frame = hitboxes.FindFrame(sprite);
            if (frame == null || frame.frameNumber < enemy.impactFrame || frame.rectangles == null)
            {
                return;
            }

            Collider2D target = enemy.Target.BodyCollider;
            if (target == null || !target.enabled)
            {
                return;
            }

            float pixelsPerUnit = sprite.pixelsPerUnit;
            Vector3 scale = transform.lossyScale;
            float mirror = artwork.flipX ? -1f : 1f;
            foreach (Rect pixels in frame.rectangles)
            {
                Vector3 localCenter = new Vector3(pixels.center.x * mirror / pixelsPerUnit, pixels.center.y / pixelsPerUnit, 0f);
                Vector2 center = transform.TransformPoint(localCenter);
                Vector2 size = new Vector2(pixels.width * Mathf.Abs(scale.x) / pixelsPerUnit, pixels.height * Mathf.Abs(scale.y) / pixelsPerUnit);
                // A conservative square also covers rotated rectangles. Skip
                // distant strips before doing the more expensive physics query.
                float diameter = size.magnitude;
                Bounds bounds = new Bounds(center, new Vector3(diameter, diameter, 1f));
                if (!bounds.Intersects(target.bounds))
                {
                    continue;
                }

                foreach (Collider2D hit in Physics2D.OverlapBoxAll(center, size, transform.eulerAngles.z))
                {
                    if (hit != target)
                    {
                        continue;
                    }

                    // Arena walls must block the damage as well as the enemy.
                    if (Physics2D.Linecast(transform.position, center, enemy.WallLayers).collider != null)
                    {
                        continue;
                    }

                    enemy.TryDeliverSpriteHit(center);
                    return;
                }
            }
        }
    }
}
