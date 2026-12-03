using System;
using UnityEngine;

namespace Talos.Enemies
{
    // Preserve original serialized enum values (0 and 1) for existing prefabs.
    public enum EnemyKind { Melee = 0, Ranged = 1, Flamer = 2, MiniDrone = 3, SpecialWalker = 4 }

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
        // Optional directional flame clips. Left diagonals mirror the right-facing art.
        public AnimationClip flameNClip, flameNEClip, flameSClip, flameSEClip;
        [Min(1)] public int impactFrame = 4;
        public bool artworkFacesRight = true;
        [Header("Ranged projectile")]
        public EnemyProjectile projectilePrefab;
        [Min(0f)] public float muzzleOffset = 0.65f;
        [Header("Variant tuning")]
        [Min(0.1f)] public float attackPlaybackSpeed = 1f;
        [Min(0.1f)] public float projectileSpeedMultiplier = 1f;
        [Min(0.1f)] public float repositionInterval = 2.5f;
        [Min(0.1f)] public float repositionDistance = 1.5f;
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
        private AnimationClip activeAttackClip;
        private float nextRepositionTime;
        private bool repositioning;
        private Vector2 repositionDestination;
        private Rect arenaBounds;
        private bool arenaConfigured;
        private LayerMask wallLayers;
        private Vector2 originalColliderOffset;
        private bool IsMelee => kind == EnemyKind.Melee || kind == EnemyKind.SpecialWalker;
        private bool LocksFacing => kind == EnemyKind.Flamer || kind == EnemyKind.MiniDrone;
        private float PlaybackSpeed => Mathf.Max(0.1f, attackPlaybackSpeed);
        private const float RangeTolerance = 0.001f;
        private static readonly int Movement = Animator.StringToHash("Base Layer.Movement");
        private static readonly int Attack = Animator.StringToHash("Base Layer.Attack");
        private static readonly int Death = Animator.StringToHash("Base Layer.Death");

        public float AttackRange => IsMelee
            ? meleeGapPixels / Mathf.Max(1f, pixelsPerUnit)
            : rangedTiles * tileWorldSize;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            hitbox = GetComponent<CircleCollider2D>();
            animator = GetComponent<Animator>();
            sprite = GetComponent<SpriteRenderer>();
            originalColliderOffset = hitbox.offset;
        }

        public void Initialize(EnemyTarget newTarget)
        {
            target = newTarget;
            nextRepositionTime = Time.time + repositionInterval;
        }

        // The spawner supplies the real arena limits and wall mask for movement and flame occlusion.
        public void ConfigureArena(Rect bounds, LayerMask walls)
        {
            arenaBounds = bounds;
            wallLayers = walls;
            arenaConfigured = true;
        }

        private bool HasTarget => target != null && target.IsTargetable && target.isActiveAndEnabled;

        private float DistanceToTarget()
        {
            if (!HasTarget) return float.PositiveInfinity;
            if (IsMelee && target.BodyCollider != null && target.BodyCollider.enabled)
            {
                ColliderDistance2D d = hitbox.Distance(target.BodyCollider);
                if (d.isValid) return Mathf.Max(0f, d.distance);
            }
            float centerDistance = Vector2.Distance(body.position, target.transform.position);
            return IsMelee ? Mathf.Max(0f, centerDistance - hitbox.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y))) : centerDistance;
        }

        private void FaceTarget()
        {
            if (!HasTarget) return;
            Vector2 delta = (Vector2)target.transform.position - body.position;
            if (delta.sqrMagnitude > 0.000001f) aim = delta.normalized;
            if (Mathf.Abs(aim.x) > 0.03f) sprite.flipX = artworkFacesRight ? aim.x < 0f : aim.x > 0f;
            // SpriteRenderer.flipX only affects the artwork, not the physics collider.
            hitbox.offset = new Vector2(sprite.flipX ? -originalColliderOffset.x : originalColliderOffset.x, originalColliderOffset.y);
        }

        private void Update()
        {
            if (state == State.Dead) return;
            if (state != State.Attack || !LocksFacing) FaceTarget();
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

            float dt = Time.deltaTime;
            switch (state)
            {
                case State.Pursue:
                    if (DistanceToTarget() <= AttackRange + RangeTolerance)
                    {
                        moving = false;
                        Stop();
                        if (Time.time >= nextAttackTime) BeginAttack();
                        else animator.speed = kind == EnemyKind.MiniDrone ? 1f : 0f;
                    }
                    else if (!moving)
                    {
                        moving = true;
                        animator.speed = 1f;
                        animator.Play(Movement, 0, 0f);
                    }
                    break;
                case State.Attack:
                    elapsed += dt * PlaybackSpeed;
                    float duration = activeAttackClip != null ? Mathf.Max(0.05f, activeAttackClip.length) : 0.8f;
                    float impactTime = attackClip != null ? (impactFrame - 1) / Mathf.Max(1, attackClip.frameRate) : 0.25f;
                    if (kind != EnemyKind.Flamer && !impactSent && elapsed >= Mathf.Clamp(impactTime, 0f, duration))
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
                        if (kind == EnemyKind.MiniDrone)
                        {
                            animator.speed = 1f;
                            animator.Play(Movement, 0, 0f); // hovering idle, also used for flight
                            if (Time.time >= nextRepositionTime) ChooseReposition();
                        }
                    }
                    break;
                case State.Recovery:
                    elapsed += dt;
                    // Leaving range resumes pursuit immediately; never back away.
                    if (DistanceToTarget() > AttackRange + RangeTolerance)
                    {
                        repositioning = false;
                        state = State.Pursue;
                        moving = true;
                        animator.speed = 1f;
                        animator.Play(Movement, 0, 0f);
                    }
                    else if (Time.time >= nextAttackTime) BeginAttack();
                    else if (kind == EnemyKind.MiniDrone && !repositioning && Time.time >= nextRepositionTime)
                        ChooseReposition();
                    break;
            }
        }

        private void FixedUpdate()
        {
            // Reposition only during the normal recovery interval, never during an attack.
            if (state == State.Recovery && repositioning && HasTarget && Time.time < nextAttackTime)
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
            repositioning = false;
            Stop();
            FaceTarget(); // lock this heading for the flamer and mini drone until the animation ends
            elapsed = 0f;
            impactSent = false;
            animator.speed = PlaybackSpeed;
            activeAttackClip = attackClip;
            int attackState = Attack;
            if (kind == EnemyKind.Flamer) attackState = ChooseFlameDirection();
            animator.Play(attackState, 0, 0f);
        }

        private void DeliverAttack()
        {
            // Recheck at the actual impact, so the player can dodge during wind-up.
            if (!HasTarget) return;
            // The mini drone commits its shot even if the player leaves its range.
            if (kind != EnemyKind.MiniDrone && DistanceToTarget() > AttackRange + 0.001f) return;
            if (IsMelee)
            {
                target.RequestHit(kind, this, target.transform.position);
                return;
            }
            if (projectilePrefab == null) return;
            Vector2 destination = target.transform.position;
            Vector2 direction = kind == EnemyKind.MiniDrone ? aim : (destination - body.position).normalized;
            if (direction.sqrMagnitude < 0.000001f) direction = aim;
            // Do not spawn beyond a player who is very close to the shooter.
            float offset = Mathf.Min(muzzleOffset, Vector2.Distance(body.position, destination) * 0.5f);
            EnemyProjectile shot = Instantiate(projectilePrefab, body.position + direction * offset, Quaternion.identity);
            shot.speed *= projectileSpeedMultiplier; // copy only; never modify the shared prefab
            shot.Launch(this, target, direction);
            ProjectileLaunched?.Invoke(shot);
        }

        // Choose a nearby side-step around the pilot. Movement happens in FixedUpdate,
        // using the recovery period instead of delaying the next scheduled shot.
        private void ChooseReposition()
        {
            nextRepositionTime = Time.time + repositionInterval;
            if (!arenaConfigured || !HasTarget) return;
            Vector2 player = target.transform.position;
            Vector2 radial = body.position - player;
            if (radial.sqrMagnitude < 0.0001f) radial = Vector2.right;
            Vector2 tangent = new Vector2(-radial.y, radial.x).normalized;
            float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            // Try both directions. Reject out-of-bounds, blocked, or out-of-range positions.
            for (int i = 0; i < 2; i++)
            {
                Vector2 candidate = body.position + tangent * (side * repositionDistance);
                Vector2 fromPlayer = candidate - player;
                if (fromPlayer.magnitude > AttackRange - 0.1f)
                    candidate = player + fromPlayer.normalized * Mathf.Max(0f, AttackRange - 0.1f);
                float margin = hitbox.radius + 0.15f;
                if (candidate.x >= arenaBounds.xMin + margin && candidate.x <= arenaBounds.xMax - margin &&
                    candidate.y >= arenaBounds.yMin + margin && candidate.y <= arenaBounds.yMax - margin &&
                    ClearPath(body.position, candidate))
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
            if (delta.sqrMagnitude < 0.000001f) return true;
            return Physics2D.CircleCast(from, hitbox.radius, delta.normalized, delta.magnitude, wallLayers).collider == null;
        }

        // Choose one of eight directions at attack start, then hold it until the
        // entire clip ends. Use the original lateral Attack_7 for left/right.
        private int ChooseFlameDirection()
        {
            float angle = Mathf.Atan2(aim.y, Mathf.Abs(aim.x)) * Mathf.Rad2Deg;
            string stateName = "Attack";
            if (angle > 67.5f && flameNClip != null) { activeAttackClip = flameNClip; stateName = "AttackN"; sprite.flipX = false; }
            else if (angle < -67.5f && flameSClip != null) { activeAttackClip = flameSClip; stateName = "AttackS"; sprite.flipX = false; }
            else if (angle > 22.5f && flameNEClip != null) { activeAttackClip = flameNEClip; stateName = "AttackNE"; sprite.flipX = aim.x < 0f; }
            else if (angle < -22.5f && flameSEClip != null) { activeAttackClip = flameSEClip; stateName = "AttackSE"; sprite.flipX = aim.x < 0f; }
            return Animator.StringToHash("Base Layer." + stateName);
        }

        // Evaluate the actual displayed sprite after the Animator updates. This uses only
        // the yellow flame pixels, not the enemy body, orange flame, or smoke. A separate
        // query (rather than a physical trigger) prevents player bullets hitting the flame.
        private void LateUpdate()
        {
            if (kind != EnemyKind.Flamer || state != State.Attack || impactSent || !HasTarget || Time.timeScale <= 0f) return;
            Sprite frame = sprite.sprite;
            if (frame == null) return;
            // The supplied north sequence uses a hyphen instead of an underscore.
            string frameName = frame.name.Replace("Attack-360", "Attack_360");
            if (!frameName.StartsWith("EliteFlame-Attack_", StringComparison.Ordinal)) return;
            if (!int.TryParse(frameName.Substring(frameName.LastIndexOf('_') + 1), out int index)) return;
            Rect[][] geometry = FlameHitGeometry.Frames;
            if (frameName.Contains("_360_NE_")) geometry = FlameHitGeometry.FramesNE;
            else if (frameName.Contains("_360_SE_")) geometry = FlameHitGeometry.FramesSE;
            else if (frameName.Contains("_360_N_")) geometry = FlameHitGeometry.FramesN;
            else if (frameName.Contains("_360_S_")) geometry = FlameHitGeometry.FramesS;
            if (index < impactFrame || index >= geometry.Length) return;
            Collider2D playerBody = target.BodyCollider;
            if (playerBody == null || !playerBody.enabled) return;
            float ppu = frame.pixelsPerUnit;
            Vector3 scale = transform.lossyScale;
            float mirror = sprite.flipX ? -1f : 1f;
            foreach (Rect pixels in geometry[index])
            {
                Vector2 center = transform.TransformPoint(new Vector3(pixels.center.x * mirror / ppu, pixels.center.y / ppu, 0f));
                Vector2 size = new Vector2(pixels.width * Mathf.Abs(scale.x) / ppu, pixels.height * Mathf.Abs(scale.y) / ppu);
                Bounds cell = new Bounds(center, new Vector3(size.x, size.y, 1f));
                if (!cell.Intersects(playerBody.bounds)) continue;
                // Only ask physics about pixel strips which overlap the player's bounding box.
                foreach (Collider2D hit in Physics2D.OverlapBoxAll(center, size, transform.eulerAngles.z))
                {
                    if (hit != playerBody) continue;
                    if (Physics2D.Linecast(body.position, center, wallLayers).collider != null) continue;
                    impactSent = true; // at most one hit per committed flame attack
                    target.RequestHit(kind, this, center);
                    return;
                }
            }
        }

        // Called by the health component; keep the existing defeat event and death animation.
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
