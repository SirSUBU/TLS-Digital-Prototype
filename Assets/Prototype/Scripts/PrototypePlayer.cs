using UnityEngine;
using UnityEngine.InputSystem;
using Talos.Enemies;

namespace Talos.Prototype
{
    // Controls the saved Player prefab: movement, weapons, health and animation.
    public sealed class PrototypePlayer : MonoBehaviour
    {
        public const int MaxHealth = 6;
        public const float DashCooldown = 2.6f;
        public const float BurstCooldown = 3.5f;
        [Tooltip("The Weapon child on the Player prefab.")]
        public SpriteRenderer weaponRenderer;
        public int Health { get; private set; } = MaxHealth;
        public EnemyTarget Target { get; private set; }

        public float DashRemaining => Mathf.Max(0, nextDashTime - Time.time);
        public float BurstRemaining => Mathf.Max(0, nextBurstTime - Time.time);
        public bool Dashing => Time.time < dashEndTime;
        private PrototypeGame game;
        private Rigidbody2D body;
        private SpriteRenderer playerRenderer;
        private Vector2 startingPosition;
        private Vector2 movementInput;
        private Vector2 aimDirection = Vector2.right;
        private Vector2 dashDirection;
        private float nextShotTime;
        private float nextDashTime;
        private float nextBurstTime;
        private float dashEndTime;
        private float invulnerableUntil;
        private float hitFlashEndTime;
        private float muzzleFlashEndTime;
        private float nextTrailTime;
        private float deathTime;
        public void Initialize(PrototypeGame owner)
        {
            game = owner;
            body = GetComponent<Rigidbody2D>();
            playerRenderer = GetComponent<SpriteRenderer>();
            startingPosition = body.position;
            // EnemyTarget is the connection to Uzziel's melee and laser attacks.
            Target = GetComponent<EnemyTarget>();
            Target.HitRequested += OnHit;
            if (weaponRenderer == null)
                Debug.LogError("Assign Player's Weapon renderer in the Inspector.", this);
        }

        private void Update()
        {
            if (game == null)
                return;
            movementInput = Vector2.zero;
            if (game.Playing)
            {
                ReadMovement();
                ReadAimAndFire();
                UpdateDashTrail();
            }

            AnimatePilot();
        }

        private void ReadMovement()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;
            movementInput.x = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1 : 0);
            movementInput.y = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1 : 0);
            // Diagonal movement should be the same speed as moving straight.
            movementInput = Vector2.ClampMagnitude(movementInput, 1);
            if (keyboard.leftShiftKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
                TryDash();
        }

        private void ReadAimAndFire()
        {
            var mouse = Mouse.current;
            if (mouse == null)
                return;
            Vector3 mouseWorldPosition = game.View.ScreenToWorldPoint(new Vector3(mouse.position.x.ReadValue(), mouse.position.y.ReadValue(), 10));
            Vector2 directionToMouse = (Vector2)mouseWorldPosition - body.position;
            if (directionToMouse.sqrMagnitude > .001f)
                aimDirection = directionToMouse.normalized;
            if (mouse.leftButton.isPressed)
                TryShoot(aimDirection, false);
            if (mouse.rightButton.wasPressedThisFrame)
                TryShoot(aimDirection, true);
        }

        private void UpdateDashTrail()
        {
            if (!Dashing || Time.time < nextTrailTime)
                return;
            nextTrailTime = Time.time + .035f;
            PrototypeEffect.Flash(transform.position, playerRenderer.sprite, game.config.spriteMaterial, new Color(.15f, .8f, 1f, .55f), .2f, 1f);
        }

        private void FixedUpdate()
        {
            if (game == null || !game.Playing)
            {
                body.linearVelocity = Vector2.zero;
                return;
            }

            body.linearVelocity = Dashing ? dashDirection * 17f : movementInput * 5.4f;
            // Walls handle normal movement. The clamp also catches a fast dash
            // that reaches a corner between physics updates.
            Rect bounds = game.Spawner.spawnArea.Bounds;
            body.position = new Vector2(Mathf.Clamp(body.position.x, bounds.xMin + .4f, bounds.xMax - .4f), Mathf.Clamp(body.position.y, bounds.yMin + .4f, bounds.yMax - .4f));
        }

        public bool TryDash()
        {
            if (!game.Playing || Time.time < nextDashTime)
                return false;
            dashDirection = movementInput.sqrMagnitude > .01f ? movementInput.normalized : aimDirection;
            dashEndTime = Time.time + .18f;
            nextDashTime = Time.time + DashCooldown;
            return true;
        }

        public bool TryShoot(Vector2 direction, bool burst)
        {
            float availableAt = burst ? nextBurstTime : nextShotTime;
            if (!game.Playing || Time.time < availableAt)
                return false;
            aimDirection = direction.sqrMagnitude > .001f ? direction.normalized : Vector2.right;
            int pelletCount = 1;
            if (burst)
                pelletCount = 5;
            else if (game.SpreadLoadout)
                pelletCount = 3;
            float angleBetweenPellets = burst ? 9f : 10f;
            for (int i = 0; i < pelletCount; i++)
            {
                // Center the spread around the mouse instead of fanning to one side.
                float angle = (i - (pelletCount - 1) * .5f) * angleBetweenPellets;
                Vector2 shotDirection = Quaternion.Euler(0, 0, angle) * aimDirection;
                PrototypeProjectile.Spawn(game, body.position + shotDirection * .6f, shotDirection);
            }

            if (burst)
                nextBurstTime = Time.time + BurstCooldown;
            else
                nextShotTime = Time.time + (game.SpreadLoadout ? .46f : .16f);
            muzzleFlashEndTime = Time.time + .075f;
            return true;
        }

        private void OnHit(EnemyKind kind, EnemyAgent source, Vector2 point)
        {
            if (!game.Playing || Time.time < invulnerableUntil)
                return;
            Health = Mathf.Max(0, Health - 1);
            hitFlashEndTime = Time.time + .16f;
            invulnerableUntil = Time.time + .7f; // Avoid losing all health from overlapping hits.
            if (Health == 0)
            {
                deathTime = Time.time;
                game.Finish(false);
            }
        }

        public void ResetPilot()
        {
            body.position = startingPosition;
            body.linearVelocity = Vector2.zero;
            Health = MaxHealth;
            movementInput = Vector2.zero;
            aimDirection = Vector2.right;
            nextDashTime = 0;
            nextBurstTime = 0;
            dashEndTime = 0;
            hitFlashEndTime = 0;
            nextShotTime = Time.time + .2f;
            invulnerableUntil = Time.time + 1f;
            Target.IsTargetable = true;
        }

        public void StopMoving()
        {
            movementInput = Vector2.zero;
            if (body != null)
                body.linearVelocity = Vector2.zero;
        }

        private void AnimatePilot()
        {
            bool moving = movementInput.sqrMagnitude > .01f;
            Sprite[] frames;
            if (Health == 0)
                frames = game.config.death;
            else if (Dashing)
                frames = game.config.dash;
            else if (moving)
                frames = game.config.run;
            else
                frames = game.config.idle;
            if (frames != null && frames.Length > 0)
            {
                int frameIndex;
                if (Health == 0)
                    frameIndex = Mathf.Min(frames.Length - 1, (int)((Time.time - deathTime) * 12));
                else
                    frameIndex = (int)(Time.time * (moving ? 10 : 5)) % frames.Length;
                playerRenderer.sprite = frames[frameIndex];
            }

            playerRenderer.flipX = aimDirection.x < 0;
            playerRenderer.color = Time.time < hitFlashEndTime ? new Color(1f, .3f, .3f) : Color.white;
            bool firing = Time.time < muzzleFlashEndTime;
            weaponRenderer.enabled = Health > 0;
            if (game.SpreadLoadout)
                weaponRenderer.sprite = firing ? game.config.shotgunFlash : game.config.shotgun;
            else
                weaponRenderer.sprite = firing ? game.config.gunFlash : game.config.gun;
            weaponRenderer.transform.localPosition = new Vector3(aimDirection.x * .15f, .02f, 0);
            weaponRenderer.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(aimDirection.y, aimDirection.x) * Mathf.Rad2Deg);
            weaponRenderer.flipY = aimDirection.x < 0;
        }

        private void OnDestroy()
        {
            if (Target != null)
                Target.HitRequested -= OnHit;
        }
    }
}
