using System;
using UnityEngine;

namespace Talos.Enemies
{
    public enum EnemyAttackStyle
    {
        Contact,
        Projectile,
        SpriteArea
    }

    // These labels identify enemies in events; behavior is configured separately.
    public enum EnemyKind
    {
        Melee = 0,
        Ranged = 1,
        Flamer = 2,
        MiniDrone = 3,
        SpecialWalker = 4,
        BossHen = 5
    }

    [DisallowMultipleComponent, RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    [RequireComponent(typeof(Animator), typeof(SpriteRenderer))]
    public sealed class EnemyAgent : MonoBehaviour
    {
        [Header("Health and attack style")]
        public EnemyKind kind;
        [Min(1)]
        public int startingHealth = 3;
        public EnemyAttackStyle attackStyle;
        [Header("Attack behavior")]
        [Tooltip("Keep aiming in the starting direction until the attack ends.")]
        public bool lockFacingDuringAttack;
        [Tooltip("Fire toward the starting aim instead of tracking the player.")]
        public bool useCommittedAim;
        [Tooltip("Finish a started attack even if the player leaves range.")]
        public bool commitAttackOutsideRange;
        public bool keepIdleAnimation;
        public bool repositionDuringRecovery;
        [Serializable]
        public class DirectionalAttack
        {
            public AnimationClip clip;
            public string animatorState;
            public float angleThreshold;
            public bool useAnglesAboveThreshold;
            public bool mirrorWithAim;
        }

        [Header("Directional attacks, checked from top to bottom")]
        public DirectionalAttack[] directionalAttacks;
        [Header("Animator state paths")]
        public string movementState = "Base Layer.Movement";
        public string attackState = "Base Layer.Attack";
        public string deathState = "Base Layer.Death";
        [Header("Fallback timing if a clip is missing")]
        public float fallbackAttackDuration = 0.8f;
        public float fallbackImpactTime = 0.25f;
        public float fallbackDeathDuration = 1f;
        [Header("Sounds and sound settings")]
        [SerializeField, Range(0f, 1f)] private float attackVolume = 1f;
        [SerializeField] private AudioClip deathSound;
        [SerializeField, Range(0f, 1f)] private float deathVolume = 1f;
        [Header("Movement and range")]
        [Min(0.01f)]
        public float moveSpeed = 3f;
        [Min(0f)]
        public float meleeGapPixels = 3f;
        [Min(1f)]
        public float pixelsPerUnit = 32f;
        [Min(0f)]
        public float rangedTiles = 7f;
        [Min(0.01f)]
        public float tileWorldSize = 1f;
        [Min(0f)]
        public float recoverySeconds = 0.25f;
        [Header("Animation timing: 1-based frame, confirm against artwork")]
        public AnimationClip attackClip;
        public AnimationClip deathClip;
        [Min(1)]
        public int impactFrame = 4;
        public bool artworkFacesRight = true;
        [Header("Ranged projectile")]
        public EnemyProjectile projectilePrefab;
        [Min(0f)]
        public float muzzleOffset = 0.65f;
        [Header("Variant tuning")]
        [Min(0.1f)]
        public float attackPlaybackSpeed = 1f;
        [Min(0.1f)]
        public float projectileSpeedMultiplier = 1f;
        [Min(0.1f)]
        public float repositionInterval = 2.5f;
        [Min(0.1f)]
        public float repositionDistance = 1.5f;

        [Header("Boss Hen (world units; walking distance, not rendered frames)")]
        public AnimationClip bossMeleeClip;
        public string bossMeleeState = "Base Layer.AttackB";
        [Min(0.1f)] public float bossStepDistance = 0.55f;
        [Min(1)] public int bossMinSteps = 12;
        [Min(1)] public int bossMaxSteps = 16;
        [Min(1)] public int bossRingCount = 12;
        [Min(0.1f)] public float bossRingRadius = 1.65f;
        public Vector2 bossMeleeMuzzle = new Vector2(-0.71875f, 1.3125f);
        public float bossBarHeight = 1.85f;
        private bool bossMeleeAttack;
        private int bossActiveState;
        private float bossWalkRemaining;
        private Vector2 lastWalkPosition;
        private bool walkedLastPhysicsStep;
        private bool miniHasAttacked;
        private float repositionDeadline;
        public bool IsSwarmMember { get; private set; }
        public bool SwarmCrossed { get; private set; }
        private Vector2 swarmHeading;
        private Vector2 swarmEnd;
        private bool swarmHit;
        private bool IsBoss => kind == EnemyKind.BossHen;
        private bool IsMini => kind == EnemyKind.MiniDrone && repositionDuringRecovery;

        public EnemyKind Kind
        {
            get
            {
                return kind;
            }
        }

        public bool IsDefeated
        {
            get
            {
                return state == State.Dead;
            }
        }

        public event Action<EnemyAgent> Defeated;
        public event Action<EnemyAgent> Removed;
        public event Action<EnemyProjectile> ProjectileLaunched;

        private enum State
        {
            Pursue,
            Attack,
            Recovery,
            Dead
        }

        private State state;
        private Rigidbody2D body;
        private CircleCollider2D hitbox;
        private Animator animator;
        private SpriteRenderer sprite;
        private EnemyTarget target;
        private AudioSource audioSource;

        private float elapsed;
        private bool impactSent;
        private Vector2 aim = Vector2.right;
        private bool moving;
        private float nextAttackTime;
        private AnimationClip activeAttackClip;
        private float nextRepositionTime;
        private bool repositioning;
        private Vector2 repositionDestination;
        private Rect arenaBounds;
        private bool arenaConfigured;
        private LayerMask wallLayers;
        private Vector2 originalColliderOffset;

        private bool IsMelee
        {
            get
            {
                return attackStyle == EnemyAttackStyle.Contact;
            }
        }

        private bool LocksFacing
        {
            get
            {
                return lockFacingDuringAttack;
            }
        }

        private float PlaybackSpeed
        {
            get
            {
                return Mathf.Max(0.1f, attackPlaybackSpeed);
            }
        }

        private const float RangeTolerance = 0.001f;
        private int Movement;
        private int Attack;
        private int Death;

        public float AttackRange
        {
            get
            {
                return IsMelee || IsBoss ? meleeGapPixels / Mathf.Max(1f, pixelsPerUnit) : rangedTiles * tileWorldSize;
            }
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            hitbox = GetComponent<CircleCollider2D>();
            animator = GetComponent<Animator>();
            audioSource = GetComponent<AudioSource>();
            sprite = GetComponent<SpriteRenderer>();
            originalColliderOffset = hitbox.offset;
            Movement = Animator.StringToHash(movementState);
            Attack = Animator.StringToHash(attackState);
            Death = Animator.StringToHash(deathState);
        }

        public void Initialize(EnemyTarget newTarget)
        {
            target = newTarget;
            nextRepositionTime = Time.time + repositionInterval;
            if (IsBoss) ResetBossWalk();
        }

        // The spawner supplies the real arena limits and wall mask for movement and flame occlusion.
        public void ConfigureArena(Rect bounds, LayerMask walls)
        {
            arenaBounds = bounds;
            wallLayers = walls;
            arenaConfigured = true;
        }

        private bool HasTarget
        {
            get
            {
                return target != null && target.IsTargetable && target.isActiveAndEnabled;
            }
        }

        private float DistanceToTarget()
        {
            if (!HasTarget)
            {
                return float.PositiveInfinity;
            }

            if ((IsMelee || IsBoss) && target.BodyCollider != null && target.BodyCollider.enabled)
            {
                ColliderDistance2D distance = hitbox.Distance(target.BodyCollider);
                if (distance.isValid)
                {
                    return Mathf.Max(0f, distance.distance);
                }
            }

            float centerDistance = Vector2.Distance(body.position, target.transform.position);
            if (!IsMelee && !IsBoss)
            {
                return centerDistance;
            }

            float scale = Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
            return Mathf.Max(0f, centerDistance - hitbox.radius * scale);
        }

        private void FaceTarget()
        {
            if (!HasTarget)
            {
                return;
            }

            Vector2 delta = (Vector2)target.transform.position - body.position;
            if (delta.sqrMagnitude > 0.000001f)
            {
                aim = delta.normalized;
            }

            if (Mathf.Abs(aim.x) > 0.03f)
            {
                sprite.flipX = artworkFacesRight ? aim.x < 0f : aim.x > 0f;
            }

            // SpriteRenderer.flipX only affects the artwork, not the physics collider.
            hitbox.offset = new Vector2(sprite.flipX ? -originalColliderOffset.x : originalColliderOffset.x, originalColliderOffset.y);
        }

        private void Update()
        {
            if (state == State.Dead || Time.timeScale <= 0f)
            {
                return;
            }

            if (IsSwarmMember) return; // scripted crossing, never aims or shoots

            if (state != State.Attack || !LocksFacing)
            {
                FaceTarget();
            }

            if (!HasTarget)
            {
                moving = false;
                repositioning = false;
                Stop();
                state = State.Pursue;
                animator.Play(Movement, 0, 0f);
                animator.speed = 0f;
                return;
            }

            switch (state)
            {
                case State.Pursue:
                    UpdatePursuit();
                    break;
                case State.Attack:
                    UpdateAttack();
                    break;
                case State.Recovery:
                    UpdateRecovery();
                    break;
            }
        }

        private void UpdatePursuit()
        {
            if (IsBoss && DistanceToTarget() > AttackRange + RangeTolerance && bossWalkRemaining <= 0f)
            {
                BeginAttack();
                return;
            }
            if (DistanceToTarget() <= AttackRange + RangeTolerance || (IsMini && miniHasAttacked))
            {
                moving = false;
                Stop();
                if (Time.time >= nextAttackTime)
                {
                    BeginAttack();
                }
                else
                {
                    animator.speed = keepIdleAnimation ? 1f : 0f;
                }
            }
            else if (!moving)
            {
                moving = true;
                animator.speed = 1f;
                animator.Play(Movement, 0, 0f);
            }
        }

        private void UpdateAttack()
        {
            elapsed += Time.deltaTime * PlaybackSpeed;
            float duration = activeAttackClip != null ? Mathf.Max(0.05f, activeAttackClip.length) : fallbackAttackDuration;
            float impactTime = activeAttackClip != null
                ? (impactFrame - 1) / Mathf.Max(1, activeAttackClip.frameRate)
                : fallbackImpactTime;
            // Read the displayed boss animation clock, not a separate frame counter.
            // This keeps frame-16 release synchronized even with low rendering FPS.
            if (IsBoss && activeAttackClip != null)
            {
                AnimatorStateInfo pose = animator.GetCurrentAnimatorStateInfo(0);
                if (pose.fullPathHash != bossActiveState) return;
                elapsed = pose.normalizedTime * duration;
            }
            if (attackStyle != EnemyAttackStyle.SpriteArea && !impactSent && elapsed >= Mathf.Clamp(impactTime, 0f, duration))
            {
                impactSent = true;
                DeliverAttack();
            }

            if (state == State.Dead)
            {
                return; // a hit callback may defeat this enemy
            }

            if (elapsed >= duration)
            {
                state = State.Recovery;
                elapsed = 0f;
                nextAttackTime = Time.time + recoverySeconds;
                if (keepIdleAnimation)
                {
                    animator.speed = 1f;
                    animator.Play(Movement, 0, 0f); // hovering idle, also used for flight
                }

                if (IsMini)
                {
                    miniHasAttacked = true;
                    ChooseRandomReposition();
                }
                else if (repositionDuringRecovery && Time.time >= nextRepositionTime)
                {
                    ChooseReposition();
                }
            }
        }

        private void UpdateRecovery()
        {
            elapsed += Time.deltaTime;
            // Individual mini drones finish a fresh movement after every full attack.
            if (IsMini)
            {
                if (repositioning && Time.time < repositionDeadline) return;
                repositioning = false;
                Stop();
                if (Time.time >= nextAttackTime) BeginAttack();
                return;
            }
            // Leaving range resumes pursuit immediately; never back away.
            if (DistanceToTarget() > AttackRange + RangeTolerance)
            {
                repositioning = false;
                state = State.Pursue;
                moving = true;
                animator.speed = 1f;
                animator.Play(Movement, 0, 0f);
            }
            else if (Time.time >= nextAttackTime)
            {
                BeginAttack();
            }
            else if (repositionDuringRecovery && !repositioning && Time.time >= nextRepositionTime)
            {
                ChooseReposition();
            }
        }

        private void FixedUpdate()
        {
            if (IsSwarmMember)
            {
                UpdateSwarmMovement();
                return;
            }
            if (IsBoss)
            {
                if (walkedLastPhysicsStep)
                    bossWalkRemaining -= Vector2.Distance(body.position, lastWalkPosition);
                lastWalkPosition = body.position;
                walkedLastPhysicsStep = state == State.Pursue && moving && HasTarget;
            }
            // Reposition only after a completed attack, never during one.
            if (state == State.Recovery && repositioning && HasTarget && (IsMini ? Time.time < repositionDeadline : Time.time < nextAttackTime))
            {
                Vector2 delta = repositionDestination - body.position;
                if (delta.sqrMagnitude < 0.0025f || !ClearPath(body.position, repositionDestination))
                {
                    repositioning = false;
                    Stop();
                    return;
                }

                body.linearVelocity = delta.normalized * Mathf.Min(moveSpeed, delta.magnitude / Time.fixedDeltaTime);
                return;
            }

            if (state != State.Pursue || !moving || !HasTarget)
            {
                Stop();
                return;
            }

            float remaining = Mathf.Max(0f, DistanceToTarget() - AttackRange);
            float stepSpeed = Mathf.Min(moveSpeed, remaining / Mathf.Max(0.0001f, Time.fixedDeltaTime));
            Vector2 direction = ((Vector2)target.transform.position - body.position).normalized;
            body.linearVelocity = direction * stepSpeed;
        }

        private void Stop()
        {
            if (body != null)
            {
                body.linearVelocity = Vector2.zero;
            }
        }

        private void BeginAttack()
        {
            state = State.Attack;
            moving = false;
            repositioning = false;
            Stop();
            FaceTarget(); // Capture the heading before entering the attack animation.
            elapsed = 0f;
            impactSent = false;
            animator.speed = PlaybackSpeed;
            activeAttackClip = attackClip;
            int stateId = ChooseDirectionalAttack();
            if (IsBoss)
            {
                bossMeleeAttack = DistanceToTarget() <= AttackRange + RangeTolerance;
                if (bossMeleeAttack)
                {
                    activeAttackClip = bossMeleeClip;
                    stateId = Animator.StringToHash(bossMeleeState);
                }
                else ResetBossWalk();
            }
            bossActiveState = stateId;
            animator.Play(stateId, 0, 0f);
            PlayAttackSound();
        }

        private void DeliverAttack()
        {
            // Recheck at the actual impact, so the player can dodge during wind-up.
            if (!HasTarget)
            {
                return;
            }

            if (IsBoss)
            {
                DeliverBossAttack();
                return;
            }
            // A committed attack may finish even if the player leaves its range.
            if (!commitAttackOutsideRange && DistanceToTarget() > AttackRange + RangeTolerance)
            {
                return;
            }

            if (IsMelee)
            {
                target.RequestHit(kind, this, target.transform.position);
                return;
            }

            if (projectilePrefab == null)
            {
                return;
            }

            Vector2 destination = target.transform.position;
            Vector2 direction = useCommittedAim ? aim : (destination - body.position).normalized;
            if (direction.sqrMagnitude < 0.000001f)
            {
                direction = aim;
            }

            // Do not spawn beyond a player who is very close to the shooter.
            float offset = Mathf.Min(muzzleOffset, Vector2.Distance(body.position, destination) * 0.5f);
            EnemyProjectile shot = Instantiate(projectilePrefab, body.position + direction * offset, Quaternion.identity);
            shot.speed *= projectileSpeedMultiplier; // copy only; never modify the shared prefab
            shot.Launch(this, target, direction);
            ProjectileLaunched?.Invoke(shot);
        }

        private void ResetBossWalk()
        {
            bossWalkRemaining = Mathf.Max(0.1f, bossStepDistance) * UnityEngine.Random.Range(
                Mathf.Max(1, bossMinSteps), Mathf.Max(bossMinSteps, bossMaxSteps) + 1);
            walkedLastPhysicsStep = false;
        }

        private void DeliverBossAttack()
        {
            if (projectilePrefab == null) return;
            if (bossMeleeAttack)
            {
                Vector2 offset = bossMeleeMuzzle;
                if (sprite.flipX) offset.x = -offset.x;
                Vector2 muzzle = body.position + offset;
                Vector2 heading = ((Vector2)target.transform.position - muzzle).normalized;
                LaunchBossShot(muzzle, heading);
                return;
            }
            // The ring appears and launches on the same impact frame (16).
            int count = Mathf.Max(1, bossRingCount);
            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2f / count;
                Vector2 heading = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                LaunchBossShot(body.position + heading * bossRingRadius, heading);
            }
        }

        private void LaunchBossShot(Vector2 position, Vector2 direction)
        {
            EnemyProjectile shot = Instantiate(projectilePrefab, position, Quaternion.identity);
            shot.speed *= projectileSpeedMultiplier;
            shot.Launch(this, target, direction);
            ProjectileLaunched?.Invoke(shot);
        }

        private void ChooseRandomReposition()
        {
            repositioning = false;
            if (!arenaConfigured || !HasTarget) return;
            float margin = hitbox.radius + 0.15f;
            Vector2 player = target.transform.position;
            // Sample in every direction from our current position, including inward.
            // Only map limits, collision clearance and travel distance constrain the choice.
            for (int i = 0; i < 24; i++)
            {
                Vector2 direction = UnityEngine.Random.insideUnitCircle.normalized;
                Vector2 candidate = body.position + direction * UnityEngine.Random.Range(
                    repositionDistance * 0.6f, repositionDistance * 1.8f);
                if (candidate.x < arenaBounds.xMin + margin || candidate.x > arenaBounds.xMax - margin ||
                    candidate.y < arenaBounds.yMin + margin || candidate.y > arenaBounds.yMax - margin ||
                    Vector2.Distance(candidate, player) < margin + 0.5f || !ClearPath(body.position, candidate)) continue;
                bool occupied = false;
                foreach (Collider2D c in Physics2D.OverlapCircleAll(candidate, margin))
                {
                    EnemyAgent other = c.GetComponentInParent<EnemyAgent>();
                    if ((other != null && other != this && !other.IsDefeated) || c.GetComponentInParent<EnemyTarget>() != null)
                    { occupied = true; break; }
                }
                if (occupied) continue;
                repositionDestination = candidate;
                repositioning = true;
                repositionDeadline = Time.time + Vector2.Distance(body.position, candidate) / Mathf.Max(0.01f, moveSpeed) + 0.5f;
                return;
            }
            // No legal destination: recover in place rather than teleport into a wall.
        }

        public void ConfigureSwarm(Vector2 heading, Vector2 end)
        {
            IsSwarmMember = true;
            swarmHeading = heading.normalized;
            swarmEnd = end;
            hitbox.isTrigger = true; // fly through walls and other drones on a fixed route
            body.bodyType = RigidbodyType2D.Kinematic;
            sprite.flipX = artworkFacesRight ? heading.x < 0f : heading.x > 0f;
            animator.speed = 1f;
            animator.Play(Movement, 0, 0f);
        }

        private void UpdateSwarmMovement()
        {
            if (IsDefeated || !HasTarget || SwarmCrossed) { Stop(); return; }
            float remaining = Vector2.Dot(swarmEnd - body.position, swarmHeading);
            if (remaining <= 0.02f) { SwarmCrossed = true; Stop(); return; }
            float travel = Mathf.Min(moveSpeed * Time.fixedDeltaTime, remaining);
            // Swept contact avoids missing the pilot between physics ticks.
            if (!swarmHit)
            {
                foreach (RaycastHit2D hit in Physics2D.CircleCastAll(body.position, hitbox.radius, swarmHeading, travel))
                {
                    if (hit.collider != null && hit.collider.GetComponentInParent<EnemyTarget>() == target)
                    {
                        swarmHit = true;
                        target.RequestHit(EnemyKind.Melee, this, hit.point);
                        break;
                    }
                }
            }
            if (!IsDefeated) body.linearVelocity = swarmHeading * (travel / Time.fixedDeltaTime);
        }

        // Choose a nearby side-step around the pilot. Movement happens in FixedUpdate,
        // using the recovery period instead of delaying the next scheduled shot.
        private void ChooseReposition()
        {
            nextRepositionTime = Time.time + repositionInterval;
            if (!arenaConfigured || !HasTarget)
            {
                return;
            }

            Vector2 player = target.transform.position;
            Vector2 radial = body.position - player;
            if (radial.sqrMagnitude < 0.0001f)
            {
                radial = Vector2.right;
            }

            Vector2 tangent = new Vector2(-radial.y, radial.x).normalized;
            float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            // Try both directions. Reject out-of-bounds, blocked, or out-of-range positions.
            for (int i = 0; i < 2; i++)
            {
                Vector2 candidate = body.position + tangent * (side * repositionDistance);
                Vector2 fromPlayer = candidate - player;
                if (fromPlayer.magnitude > AttackRange - 0.1f)
                {
                    candidate = player + fromPlayer.normalized * Mathf.Max(0f, AttackRange - 0.1f);
                }

                float margin = hitbox.radius + 0.15f;
                bool insideArena = candidate.x >= arenaBounds.xMin + margin
                    && candidate.x <= arenaBounds.xMax - margin
                    && candidate.y >= arenaBounds.yMin + margin
                    && candidate.y <= arenaBounds.yMax - margin;

                if (insideArena && ClearPath(body.position, candidate))
                {
                    repositionDestination = candidate;
                    repositioning = true;
                    return;
                }

                side = -side;
            }
        }

        private bool ClearPath(Vector2 from, Vector2 to)
        {
            Vector2 delta = to - from;
            if (delta.sqrMagnitude < 0.000001f)
            {
                return true;
            }

            return Physics2D.CircleCast(from, hitbox.radius, delta.normalized, delta.magnitude, wallLayers).collider == null;
        }

        // Direction rules live on the prefab. Left-facing attacks can reuse
        // right-facing artwork without tying combat to an enemy name.
        private int ChooseDirectionalAttack()
        {
            float angle = Mathf.Atan2(aim.y, Mathf.Abs(aim.x)) * Mathf.Rad2Deg;
            if (directionalAttacks != null)
            {
                foreach (DirectionalAttack direction in directionalAttacks)
                {
                    if (direction == null || direction.clip == null)
                    {
                        continue;
                    }

                    bool matches = direction.useAnglesAboveThreshold ? angle > direction.angleThreshold : angle < direction.angleThreshold;
                    if (!matches)
                    {
                        continue;
                    }

                    activeAttackClip = direction.clip;
                    sprite.flipX = direction.mirrorWithAim && aim.x < 0f;
                    return Animator.StringToHash(direction.animatorState);
                }
            }

            return Attack;
        }

        public EnemyTarget Target
        {
            get
            {
                return target;
            }
        }

        public LayerMask WallLayers
        {
            get
            {
                return wallLayers;
            }
        }

        public bool CanDealSpriteDamage
        {
            get
            {
                return attackStyle == EnemyAttackStyle.SpriteArea
                    && state == State.Attack
                    && !impactSent
                    && HasTarget
                    && Time.timeScale > 0f;
            }
        }

        // The sprite-hitbox component calls this after finding a visible hit.
        // One committed attack can only damage the target once.
        public bool TryDeliverSpriteHit(Vector2 point)
        {
            if (!CanDealSpriteDamage)
            {
                return false;
            }

            impactSent = true;
            target.RequestHit(kind, this, point);
            return true;
        }

        // Called by the health component; keep the existing defeat event and death animation.
        public void Defeat()
        {
            if (IsDefeated)
            {
                return;
            }

            state = State.Dead;
            moving = false;
            Stop();
            hitbox.enabled = false;
            body.simulated = false;
            animator.speed = 1f;
            animator.Play(Death, 0, 0f);
            PlayDeathSound();
            Defeated?.Invoke(this);
            Destroy(gameObject, deathClip != null ? Mathf.Max(0.05f, deathClip.length) : fallbackDeathDuration);
        }

        // Cleanup (retry/scene teardown) deliberately does not emit Defeated.
        public void Despawn()
        {
            state = State.Dead;
            moving = false;
            Stop();
            if (hitbox != null)
            {
                hitbox.enabled = false;
            }

            if (body != null)
            {
                body.simulated = false;
            }

            enabled = false;
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            Removed?.Invoke(this);
        }
        
        private void PlayAttackSound()
        {            
            if (audioSource != null && audioSource.clip != null)
                audioSource.PlayOneShot(audioSource.clip, attackVolume);
        }

        private void PlayDeathSound()
        {
            if (deathSound == null) return;

            GameObject soundObject = new GameObject("Death sound");
            AudioSource source = soundObject.AddComponent<AudioSource>();

            source.clip = deathSound;
            source.spatialBlend = 0f; // 2D: no distance attenuation
            source.volume = 1f;
            source.Play();

            Destroy(soundObject, deathSound.length);
        }
    }
}
