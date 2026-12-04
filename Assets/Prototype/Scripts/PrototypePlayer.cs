using UnityEngine;
using UnityEngine.InputSystem;
using Talos.Enemies;
using Talos.Weapons;
using Talos.Progression;

namespace Talos.Prototype
{
    // Controls the saved Player prefab: movement, weapons, health and animation.
    public sealed class PrototypePlayer : MonoBehaviour
    {
        // Tuning values: change these to adjust movement and ability timing.
        public const int MaxHealth = 6;
        private const float MoveSpeed = 5.4f;
        private const float DashSpeed = 17f;
        private const float DashDuration = 0.18f;
        public const float DashCooldown = 2.6f;
        public const float BurstCooldown = 3.5f;

        [Tooltip("The Weapon child on the Player prefab.")]
        public SpriteRenderer weaponRenderer;

        [Tooltip("Optional: configurable guns and bursts for the PlayerAbilities scene.")]
        public PlayerWeapons weapons;
        public PlayerStats stats;

        [Header("Sounds and sound settings")]
        [SerializeField, Range(0f, 1f)] private float attackVolume = 1f;
        [SerializeField] private AudioClip deathSound;
        [SerializeField, Range(0f, 1f)] private float deathVolume = 1f;

        public float AttackDamage(float baseDamage)
        {
            return baseDamage * (stats == null ? 1f : stats.DamageMultiplier);
        }

        public int MaximumHealth
        {
            get
            {
                return stats == null ? MaxHealth : stats.MaximumHealth;
            }
        }

        public float DashCooldownDuration
        {
            get
            {
                return stats == null ? DashCooldown : stats.baseStats.dashCooldown;
            }
        }

        [Header("Death animation")]
        [Min(1f)]
        public float deathFramesPerSecond = 12f;

        public bool IsDying
        {
            get
            {
                if (Health > 0 || game == null || game.config.death == null)
                {
                    return false;
                }

                float duration = game.config.death.Length / Mathf.Max(1f, deathFramesPerSecond);
                return Time.unscaledTime - deathTime < duration;
            }
        }

        // Other scripts can read Health, but only this script can change it.
        public int Health { get; private set; } = MaxHealth;
        public EnemyTarget Target { get; private set; }

        public float DashRemaining
        {
            get
            {
                return Mathf.Max(0, nextDashTime - Time.time);
            }
        }

        public float BurstRemaining
        {
            get
            {
                if (weapons != null)
                {
                    return weapons.BurstRemaining;
                }

                return Mathf.Max(0, nextBurstTime - Time.time);
            }
        }

        public bool Dashing
        {
            get
            {
                return Time.time < dashEndTime;
            }
        }

        // Cached components: assigned once in Initialize, then reused each frame.
        private PrototypeGame game;
        private Rigidbody2D body;
        private SpriteRenderer playerRenderer;
        private AudioSource audioSource;

        // Movement directions and the position to return to on retry.
        private Vector2 startingPosition;
        private Vector2 movementInput;
        private Vector2 aimDirection = Vector2.right;
        private Vector2 dashDirection;

        // These store game-time timestamps, not counters that decrease each frame.
        // Time.time stops during pause, so these cooldowns pause too.
        private float nextShotTime;
        private float nextDashTime;
        private float nextBurstTime;
        private float dashEndTime;
        private float invulnerableUntil;
        private float hitFlashEndTime;
        private float muzzleFlashEndTime;
        private float nextTrailTime;
        private float deathTime;

        // Game Manager calls this once at startup. Get the components already on
        // the Player prefab and remember its scene position for retry.
        public void Initialize(PrototypeGame owner)
        {
            game = owner;
            body = GetComponent<Rigidbody2D>();
            playerRenderer = GetComponent<SpriteRenderer>();
            audioSource = GetComponent<AudioSource>();
            startingPosition = body.position;

            if (stats != null)
            {
                stats.Initialize(game, this);
                stats.StatsChanged += OnStatsChanged;
            }

            Health = MaximumHealth;

            // EnemyTarget is the connection to Uzziel's melee and laser attacks.
            Target = GetComponent<EnemyTarget>();
            Target.HitRequested += OnHit;

            if (weaponRenderer == null)
            {
                Debug.LogError("Assign Player's Weapon renderer in the Inspector.", this);
            }
        }

        // Update runs every frame. Read input here so quick key presses are not
        // missed. FixedUpdate below is responsible for actual physics movement.
        private void Update()
        {
            if (game == null)
            {
                return;
            }

            movementInput = Vector2.zero;

            if (game.Playing)
            {
                ReadMovement();
                ReadAimAndFire();
                UpdateDashTrail();
            }

            AnimatePilot();
        }

        // Build a direction from the keys: right/up are positive, left/down are
        // negative. Clamp it so diagonals do not move faster.
        private void ReadMovement()
        {
            var keyboard = Keyboard.current;

            if (keyboard == null)
            {
                return;
            }

            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed)
            {
                movementInput.x += 1;
            }

            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed)
            {
                movementInput.x -= 1;
            }

            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed)
            {
                movementInput.y += 1;
            }

            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed)
            {
                movementInput.y -= 1;
            }

            // Diagonal movement should be the same speed as moving straight.
            movementInput = Vector2.ClampMagnitude(movementInput, 1);

            if (keyboard.leftShiftKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
            {
                TryDash();
            }
        }

        // Mouse coordinates are screen pixels. Convert them to a world position,
        // then aim from the player toward that position.
        private void ReadAimAndFire()
        {
            if (weapons != null)
            {
                weapons.ReadSelectionInput();
            }

            var mouse = Mouse.current;

            if (mouse == null)
            {
                return;
            }

            Vector2 mousePixels = mouse.position.ReadValue();
            Vector3 screenPosition = new Vector3(mousePixels.x, mousePixels.y, 10);
            Vector3 mouseWorldPosition = game.View.ScreenToWorldPoint(screenPosition);
            Vector2 directionToMouse = (Vector2)mouseWorldPosition - body.position;

            if (directionToMouse.sqrMagnitude > 0.001f)
            {
                aimDirection = directionToMouse.normalized;
            }

            if (mouse.leftButton.isPressed)
            {
                TryShoot(aimDirection, false);
            }

            if (mouse.rightButton.wasPressedThisFrame)
            {
                TryShoot(aimDirection, true);
            }
        }

        // Leave a fading copy of the player sprite behind during a dash.
        // The time check limits how often a new copy is made.
        private void UpdateDashTrail()
        {
            if (!Dashing || Time.time < nextTrailTime)
            {
                return;
            }

            nextTrailTime = Time.time + 0.035f;
            PrototypeEffect.Flash(transform.position,
                playerRenderer.sprite,
                game.config.spriteMaterial,
                new Color(0.15f, 0.8f, 1f, 0.55f),
                0.2f,
                1f);
        }

        // Unity calls FixedUpdate on the physics schedule. Set Rigidbody2D velocity
        // here rather than moving the Transform directly.
        private void FixedUpdate()
        {
            if (game == null || !game.Playing)
            {
                body.linearVelocity = Vector2.zero;
                return;
            }

            if (Dashing)
            {
                float speed = stats == null ? DashSpeed : stats.baseStats.dashSpeed;
                body.linearVelocity = dashDirection * speed;
            }
            else
            {
                float speed = stats == null ? MoveSpeed : stats.baseStats.moveSpeed;
                body.linearVelocity = movementInput * speed;
            }

            // Walls handle normal movement. The clamp also catches a fast dash
            // that reaches a corner between physics updates.
            Rect bounds = game.Spawner.spawnArea.Bounds;
            body.position = new Vector2(Mathf.Clamp(body.position.x, bounds.xMin + 0.4f, bounds.xMax - 0.4f),
                Mathf.Clamp(body.position.y, bounds.yMin + 0.4f, bounds.yMax - 0.4f));
        }

        // A cooldown stores the time when another dash becomes available.
        // Dash in the movement direction, or toward the mouse if standing still.
        public bool TryDash()
        {
            if (!game.Playing || Time.time < nextDashTime)
            {
                return false;
            }

            if (movementInput.sqrMagnitude > 0.01f)
            {
                dashDirection = movementInput.normalized;
            }
            else
            {
                dashDirection = aimDirection;
            }

            float duration = stats == null ? DashDuration : stats.baseStats.dashDuration;
            dashEndTime = Time.time + duration;
            nextDashTime = Time.time + DashCooldownDuration;
            return true;
        }

        // The ability scene uses PlayerWeapons. The original prototype scene
        // keeps its original firing behavior until the team chooses to migrate it.
        public bool TryShoot(Vector2 direction, bool burst)
        {
            if (weapons != null)
            {
                bool fired = weapons.TryFire(direction, burst);

                if (fired)
                {
                    aimDirection = direction.normalized;
                    muzzleFlashEndTime = Time.time + 0.075f;
                    PlayAttackSound();
                }

                return fired;
            }

            float availableAt = nextShotTime;

            if (burst)
            {
                availableAt = nextBurstTime;
            }

            if (!game.Playing || Time.time < availableAt)
            {
                return false;
            }

            // Normalize keeps direction separate from speed. Use right as a fallback
            // if the caller gives us a direction with almost no length.
            aimDirection = Vector2.right;

            if (direction.sqrMagnitude > 0.001f)
            {
                aimDirection = direction.normalized;
            }

            int pelletCount = 1;

            if (burst)
            {
                pelletCount = 5;
            }
            else if (game.SpreadLoadout)
            {
                pelletCount = 3;
            }

            float angleBetweenPellets = burst ? 9f : 10f;

            for (int i = 0; i < pelletCount; i++)
            {
                // Center the spread around the mouse instead of fanning to one side.
                float angle = (i - (pelletCount - 1) * 0.5f) * angleBetweenPellets;
                Vector2 shotDirection = Quaternion.Euler(0, 0, angle) * aimDirection;
                PrototypeProjectile.Spawn(game, body.position + shotDirection * 0.6f, shotDirection);
            }

            if (burst)
            {
                nextBurstTime = Time.time + BurstCooldown;
            }
            else if (game.SpreadLoadout)
            {
                nextShotTime = Time.time + 0.46f;
            }
            else
            {
                nextShotTime = Time.time + 0.16f;
            }

            muzzleFlashEndTime = Time.time + 0.075f;
            PlayAttackSound();
            return true;
        }

        // EnemyTarget calls this for a melee hit or enemy laser. Brief invulnerability
        // prevents several overlapping enemies from removing all health at once.
        private void OnHit(EnemyKind kind, EnemyAgent source, Vector2 point)
        {
            if (!game.Playing || Time.time < invulnerableUntil)
            {
                return;
            }

            int damage = stats == null ? 1 : stats.IncomingDamage();
            Health = Mathf.Max(0, Health - damage);
            if (stats != null)
            {
                stats.NotifyDamageTaken();
            }
            hitFlashEndTime = Time.time + 0.16f;
            float protection = stats == null ? 0.7f : stats.baseStats.hitInvulnerability;
            invulnerableUntil = Time.time + protection;

            if (Health == 0)
            {
                deathTime = Time.unscaledTime;
                dashEndTime = 0f;
                hitFlashEndTime = 0f;
                muzzleFlashEndTime = 0f;
                body.linearVelocity = Vector2.zero;
                body.simulated = false;
                PlayDeathSound();
                game.Finish(false);
                AnimatePilot();
            }
        }

        // Restore the player for a new round. Use the position placed in the scene,
        // not a hard-coded world position.
        public void ResetPilot()
        {
            if (stats != null)
            {
                stats.ResetForNewRun();
            }

            body.simulated = true;
            body.position = startingPosition;
            body.linearVelocity = Vector2.zero;
            Health = MaximumHealth;
            movementInput = Vector2.zero;
            aimDirection = Vector2.right;

            // Clear ability and damage timers before the new round.
            nextDashTime = 0;
            nextBurstTime = 0;
            dashEndTime = 0;
            hitFlashEndTime = 0;
            nextShotTime = Time.time + 0.2f;
            invulnerableUntil = Time.time + 1f;

            Target.IsTargetable = true;
        }

        // Clear input and velocity when the round ends so the player stops immediately.
        public void StopMoving()
        {
            movementInput = Vector2.zero;

            if (body != null)
            {
                body.linearVelocity = Vector2.zero;
            }
        }

        public void Heal(int amount)
        {
            if (amount > 0 && game.Playing && Health > 0)
            {
                Health = Mathf.Min(MaximumHealth, Health + amount);
            }
        }

        private void OnStatsChanged()
        {
            // Raising capacity does not heal. Swapping HP items cannot refill it.
            Health = Mathf.Min(Health, MaximumHealth);
        }

        // Choose the sprite frames for the current action, then update the weapon.
        // These are sprite-frame animations, not an Animator state machine.
        private void AnimatePilot()
        {
            bool moving = movementInput.sqrMagnitude > 0.01f;
            Sprite[] frames;

            if (Health == 0)
            {
                frames = game.config.death;
            }
            else if (Dashing)
            {
                frames = game.config.dash;
            }
            else if (moving)
            {
                frames = game.config.run;
            }
            else
            {
                frames = game.config.idle;
            }

            if (frames != null && frames.Length > 0)
            {
                int frameIndex;

                if (Health == 0)
                {
                    // Play death once, then hold its last frame.
                    float elapsed = Time.unscaledTime - deathTime;
                    frameIndex = Mathf.Clamp((int)(elapsed * deathFramesPerSecond), 0, frames.Length - 1);
                }
                else
                {
                    // The % operator wraps back to frame zero, making these animations loop.
                    int framesPerSecond = moving ? 10 : 5;
                    frameIndex = (int)(Time.time * framesPerSecond) % frames.Length;
                }

                playerRenderer.sprite = frames[frameIndex];
            }

            playerRenderer.flipX = aimDirection.x < 0;
            playerRenderer.color = Time.time < hitFlashEndTime ? new Color(1f, 0.3f, 0.3f) : Color.white;
            AnimateWeapon();
        }

        // Show the selected gun and point it toward the mouse. Flash sprites
        // briefly replace the normal weapon sprite after a shot.
        private void AnimateWeapon()
        {
            bool firing = Time.time < muzzleFlashEndTime;
            weaponRenderer.enabled = Health > 0;

            if (weapons != null)
            {
                WeaponDefinition held = weapons.ActiveWeapon;
                weaponRenderer.enabled = Health > 0 && held != null;

                if (held != null)
                {
                    weaponRenderer.sprite = held.sprite;

                    if (firing && held.firingSprite != null)
                    {
                        weaponRenderer.sprite = held.firingSprite;
                    }
                }
            }
            else if (game.SpreadLoadout)
            {
                weaponRenderer.sprite = firing ? game.config.shotgunFlash : game.config.shotgun;
            }
            else
            {
                weaponRenderer.sprite = firing ? game.config.gunFlash : game.config.gun;
            }

            weaponRenderer.transform.localPosition = new Vector3(aimDirection.x * 0.15f, 0.02f, 0);
            // Atan2 turns a direction into an angle; Unity's rotation uses degrees.
            float aimAngle = Mathf.Atan2(aimDirection.y, aimDirection.x) * Mathf.Rad2Deg;
            weaponRenderer.transform.rotation = Quaternion.Euler(0, 0, aimAngle);
            weaponRenderer.flipY = aimDirection.x < 0;
        }

        // Stop listening for hits when this player is removed or Play Mode ends.
        private void OnDestroy()
        {
            if (stats != null)
            {
                stats.StatsChanged -= OnStatsChanged;
            }

            if (Target != null)
            {
                Target.HitRequested -= OnHit;
            }
        }

        private void PlayAttackSound()
        {
            if (audioSource != null && audioSource.clip != null)
            {
                audioSource.PlayOneShot(audioSource.clip, attackVolume);
            }
        }

        private void PlayDeathSound()
        {
            if (deathSound == null)
            {
                return;
            }

            GameObject soundObject = new GameObject("Death sound");
            AudioSource source = soundObject.AddComponent<AudioSource>();

            source.clip = deathSound;
            source.spatialBlend = 0f; // 2D: no distance attenuation
            source.volume = deathVolume;
            source.Play();

            Destroy(soundObject, deathSound.length);
        }
    }
}
