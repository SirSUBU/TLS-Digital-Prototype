using UnityEngine;
using UnityEngine.InputSystem;
using Talos.Enemies;

namespace Talos.Prototype
{
    public sealed class PrototypePlayer : MonoBehaviour
    {
        public const int MaxHealth = 6;
        public const float DashCooldown = 2.6f, BurstCooldown = 3.5f;
        public int Health { get; private set; } = MaxHealth;
        public EnemyTarget Target { get; private set; }
        public float DashRemaining => Mathf.Max(0,nextDash-Time.time);
        public float BurstRemaining => Mathf.Max(0,nextBurst-Time.time);
        public bool Dashing => Time.time < dashUntil;
        private PrototypeGame game;
        private Rigidbody2D body;
        private SpriteRenderer sprite, gun;
        private Vector2 move, aim = Vector2.right, dashDirection;
        private float nextFire, nextDash, nextBurst, dashUntil, invulnerableUntil, flashUntil, shotUntil, nextTrail, deathAt;

        public void Initialize(PrototypeGame owner)
        {
            game = owner;
            body = GetComponent<Rigidbody2D>();
            sprite = GetComponent<SpriteRenderer>();
            sprite.sharedMaterial = game.config.spriteMaterial;
            sprite.sortingOrder = 10;
            Target = GetComponent<EnemyTarget>();
            Target.HitRequested += OnHit;
            var weapon = new GameObject("Blaster"); weapon.transform.SetParent(transform,false);
            gun = weapon.AddComponent<SpriteRenderer>();
            gun.sharedMaterial = game.config.spriteMaterial;
            gun.sortingOrder = 11;
        }

        private void Update()
        {
            if (game == null) return;
            move = Vector2.zero;
            var k = Keyboard.current;
            var mouse = Mouse.current;
            if (game.Playing)
            {
                if (k != null)
                {
                    move.x = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0);
                    move.y = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0);
                    move = Vector2.ClampMagnitude(move,1);
                    if (k.leftShiftKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame) TryDash();
                }
                if (mouse != null)
                {
                    Vector3 point = game.View.ScreenToWorldPoint(new Vector3(mouse.position.x.ReadValue(),mouse.position.y.ReadValue(),10));
                    Vector2 delta = (Vector2)point-body.position;
                    if (delta.sqrMagnitude > .001f) aim = delta.normalized;
                    if (mouse.leftButton.isPressed) TryShoot(aim,false);
                    if (mouse.rightButton.wasPressedThisFrame) TryShoot(aim,true);
                }
                if (Dashing && Time.time >= nextTrail)
                {
                    nextTrail=Time.time+.035f;
                    PrototypeEffect.Flash(transform.position,sprite.sprite,game.config.spriteMaterial,new Color(.15f,.8f,1f,.55f),.2f,1f);
                }
            }
            AnimatePilot();
        }

        private void FixedUpdate()
        {
            if (game == null || !game.Playing) { body.linearVelocity = Vector2.zero; return; }
            body.linearVelocity = Dashing ? dashDirection*17f : move*5.4f;
            // Physics walls stop ordinary movement; clamp catches extreme dash corner cases.
            body.position = new Vector2(Mathf.Clamp(body.position.x,-21.6f,21.6f),Mathf.Clamp(body.position.y,-17.6f,17.6f));
        }

        public bool TryDash()
        {
            if (!game.Playing || Time.time < nextDash) return false;
            dashDirection = move.sqrMagnitude > .01f ? move.normalized : aim;
            dashUntil = Time.time+.18f;
            nextDash = Time.time+DashCooldown;
            return true;
        }

        public bool TryShoot(Vector2 direction, bool burst)
        {
            if (!game.Playing || (burst ? Time.time < nextBurst : Time.time < nextFire)) return false;
            aim = direction.sqrMagnitude > .001f ? direction.normalized : Vector2.right;
            int count = burst ? 5 : game.SpreadLoadout ? 3 : 1;
            float step = burst ? 9f : 10f;
            for (int i=0;i<count;i++)
            {
                Vector2 heading = Quaternion.Euler(0,0,(i-(count-1)*.5f)*step)*aim;
                PrototypeProjectile.Spawn(game,body.position+heading*.6f,heading);
            }
            if (burst) nextBurst=Time.time+BurstCooldown;
            else nextFire=Time.time+(game.SpreadLoadout ? .46f : .16f);
            shotUntil=Time.time+.075f;
            return true;
        }

        private void OnHit(EnemyKind kind, EnemyAgent source, Vector2 point)
        {
            if (!game.Playing || Time.time < invulnerableUntil) return;
            Health=Mathf.Max(0,Health-1);
            flashUntil=Time.time+.16f;
            invulnerableUntil=Time.time+.7f;
            if (Health==0) { deathAt=Time.time; game.Finish(false); }
        }

        public void ResetPilot()
        {
            body.position=Vector2.zero; body.linearVelocity=Vector2.zero;
            Health=MaxHealth; move=Vector2.zero; aim=Vector2.right;
            nextDash=nextBurst=dashUntil=flashUntil=0;
            nextFire=Time.time+.2f; invulnerableUntil=Time.time+1f;
            Target.IsTargetable=true;
        }
        public void StopMoving() { move=Vector2.zero; if(body!=null)body.linearVelocity=Vector2.zero; }

        private void AnimatePilot()
        {
            Sprite[] frames=Health==0 ? game.config.death : Dashing ? game.config.dash : move.sqrMagnitude>.01f ? game.config.run : game.config.idle;
            if(frames!=null && frames.Length>0)
            {
                int index=Health==0 ? Mathf.Min(frames.Length-1,(int)((Time.time-deathAt)*12)) : (int)(Time.time*(move.sqrMagnitude>.01f?10:5))%frames.Length;
                sprite.sprite=frames[index];
            }
            sprite.flipX=aim.x<0;
            sprite.color=Time.time<flashUntil ? new Color(1f,.3f,.3f) : Color.white;
            gun.enabled=Health>0;
            gun.sprite = game.SpreadLoadout
                ? (Time.time < shotUntil ? game.config.shotgunFlash : game.config.shotgun)
                : (Time.time < shotUntil ? game.config.gunFlash : game.config.gun);
            gun.transform.localPosition=new Vector3(aim.x*.15f,.02f,0);
            gun.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(aim.y,aim.x)*Mathf.Rad2Deg);
            gun.flipY=aim.x<0;
        }
        private void OnDestroy(){if(Target!=null)Target.HitRequested-=OnHit;}
    }
}
