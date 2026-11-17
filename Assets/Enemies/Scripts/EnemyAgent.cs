using System;
using UnityEngine;

namespace Talos.Enemies
{
    public enum EnemyKind { Melee, Ranged }

    [DisallowMultipleComponent, RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    [RequireComponent(typeof(Animator), typeof(SpriteRenderer))]
    public sealed class EnemyAgent : MonoBehaviour
    {
        [Header("Behavior (prototype tuning)")]
        public EnemyKind kind;
        [Min(0.01f)] public float moveSpeed = 3f;
        [Min(0f)] public float meleeGapPixels = 3f;
        [Min(1f)] public float pixelsPerUnit = 32f;
        [Min(0f)] public float rangedTiles = 7f;
        [Min(0.01f)] public float tileWorldSize = 1f;
        [Min(0f)] public float recoverySeconds = 0.25f;
        [Header("Animation timing: 1-based frame, confirm against artwork")]
        public AnimationClip attackClip;
        public AnimationClip deathClip;
        [Min(1)] public int impactFrame = 4;
        public bool artworkFacesRight = true;
        [Header("Ranged projectile")]
        public EnemyProjectile projectilePrefab;
        [Min(0f)] public float muzzleOffset = 0.65f;
        public EnemyKind Kind => kind;
        public bool IsDefeated => state == State.Dead;
        public event Action<EnemyAgent> Defeated;
        public event Action<EnemyAgent> Removed;
        public event Action<EnemyProjectile> ProjectileLaunched;

        private enum State { Pursue, Attack, Recovery, Dead }
        private State state;
        private Rigidbody2D body;
        private CircleCollider2D hitbox;
        private Animator animator;
        private SpriteRenderer sprite;
        private EnemyTarget target;
        private float elapsed;
        private bool impactSent;
        private Vector2 aim = Vector2.right;
        private bool moving;
        private float nextAttackTime;
        private const float RangeTolerance = 0.001f;
        private static readonly int Movement = Animator.StringToHash("Base Layer.Movement");
        private static readonly int Attack = Animator.StringToHash("Base Layer.Attack");
        private static readonly int Death = Animator.StringToHash("Base Layer.Death");

        public float AttackRange => kind == EnemyKind.Melee
            ? meleeGapPixels / Mathf.Max(1f, pixelsPerUnit)
            : rangedTiles * tileWorldSize;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            hitbox = GetComponent<CircleCollider2D>();
            animator = GetComponent<Animator>();
            sprite = GetComponent<SpriteRenderer>();
        }

        public void Initialize(EnemyTarget newTarget) { target = newTarget; }

        private bool HasTarget => target != null && target.IsTargetable && target.isActiveAndEnabled;

        private float DistanceToTarget()
        {
            if (!HasTarget) return float.PositiveInfinity;
            if (kind == EnemyKind.Melee && target.BodyCollider != null && target.BodyCollider.enabled)
            {
                ColliderDistance2D d = hitbox.Distance(target.BodyCollider);
                if (d.isValid) return Mathf.Max(0f, d.distance);
            }
            float centerDistance = Vector2.Distance(body.position, target.transform.position);
            return kind == EnemyKind.Melee ? Mathf.Max(0f, centerDistance - hitbox.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y))) : centerDistance;
        }

        private void FaceTarget()
        {
            if (!HasTarget) return;
            Vector2 delta = (Vector2)target.transform.position - body.position;
            if (delta.sqrMagnitude > 0.000001f) aim = delta.normalized;
            if (Mathf.Abs(aim.x) > 0.03f) sprite.flipX = artworkFacesRight ? aim.x < 0f : aim.x > 0f;
        }

        private void Update()
        {
            if (state == State.Dead) return;
            FaceTarget();
            if (!HasTarget)
            {
                moving = false;
                Stop();
                state = State.Pursue;
                animator.Play(Movement, 0, 0f);
                animator.speed = 0f;
                return;
            }

            float dt = Time.deltaTime;
            switch (state)
            {
                case State.Pursue:
                    if (DistanceToTarget() <= AttackRange + RangeTolerance)
                    {
                        moving = false;
                        Stop();
                        if (Time.time >= nextAttackTime) BeginAttack();
                        else animator.speed = 0f;
                    }
                    else if (!moving)
                    {
                        moving = true;
                        animator.speed = 1f;
                        animator.Play(Movement, 0, 0f);
                    }
                    break;
                case State.Attack:
                    elapsed += dt;
                    float duration = attackClip != null ? Mathf.Max(0.05f, attackClip.length) : 0.8f;
                    float impactTime = attackClip != null ? (impactFrame - 1) / Mathf.Max(1, attackClip.frameRate) : 0.25f;
                    if (!impactSent && elapsed >= Mathf.Clamp(impactTime, 0f, duration))
                    {
                        impactSent = true;
                        DeliverAttack();
                    }
                    if (state == State.Dead) break; // a hit callback may defeat this enemy
                    if (elapsed >= duration)
                    {
                        state = State.Recovery;
                        elapsed = 0f;
                        nextAttackTime = Time.time + recoverySeconds;
                    }
                    break;
                case State.Recovery:
                    elapsed += dt;
                    // Leaving range resumes pursuit immediately; never back away.
                    if (DistanceToTarget() > AttackRange + RangeTolerance)
                    {
                        state = State.Pursue;
                        moving = true;
                        animator.speed = 1f;
                        animator.Play(Movement, 0, 0f);
                    }
                    else if (Time.time >= nextAttackTime) BeginAttack();
                    break;
            }
        }

        private void FixedUpdate()
        {
            if (state != State.Pursue || !moving || !HasTarget) { Stop(); return; }
            float remaining = Mathf.Max(0f, DistanceToTarget() - AttackRange);
            float stepSpeed = Mathf.Min(moveSpeed, remaining / Mathf.Max(0.0001f, Time.fixedDeltaTime));
            Vector2 direction = ((Vector2)target.transform.position - body.position).normalized;
            body.linearVelocity = direction * stepSpeed;
        }

        private void Stop() { if (body != null) body.linearVelocity = Vector2.zero; }

        private void BeginAttack()
        {
            state = State.Attack;
            moving = false;
            Stop();
            elapsed = 0f;
            impactSent = false;
            animator.speed = 1f;
            animator.Play(Attack, 0, 0f);
        }

        private void DeliverAttack()
        {
            // Recheck at the actual impact, so the player can dodge during wind-up.
            if (!HasTarget || DistanceToTarget() > AttackRange + 0.001f) return;
            if (kind == EnemyKind.Melee)
            {
                target.RequestHit(kind, this, target.transform.position);
                return;
            }
            if (projectilePrefab == null) return;
            Vector2 destination = target.transform.position;
            Vector2 direction = (destination - body.position).normalized;
            if (direction.sqrMagnitude < 0.000001f) direction = aim;
            // Do not spawn beyond a player who is very close to the shooter.
            float offset = Mathf.Min(muzzleOffset, Vector2.Distance(body.position, destination) * 0.5f);
            EnemyProjectile shot = Instantiate(projectilePrefab, body.position + direction * offset, Quaternion.identity);
            shot.Launch(this, target, direction);
            ProjectileLaunched?.Invoke(shot);
        }

        // Call once from the eventual enemy-health component; no numeric HP assumed.
        public void Defeat()
        {
            if (IsDefeated) return;
            state = State.Dead;
            moving = false;
            Stop();
            hitbox.enabled = false;
            body.simulated = false;
            animator.speed = 1f;
            animator.Play(Death, 0, 0f);
            Defeated?.Invoke(this);
            Destroy(gameObject, deathClip != null ? Mathf.Max(0.05f, deathClip.length) : 1f);
        }

        // Cleanup (retry/scene teardown) deliberately does not emit Defeated.
        public void Despawn()
        {
            state = State.Dead;
            moving = false;
            Stop();
            if (hitbox != null) hitbox.enabled = false;
            if (body != null) body.simulated = false;
            enabled = false;
            Destroy(gameObject);
        }
        private void OnDestroy() { Removed?.Invoke(this); }
    }
}
