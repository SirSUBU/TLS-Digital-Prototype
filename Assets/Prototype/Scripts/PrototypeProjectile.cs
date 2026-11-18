using UnityEngine;
using Talos.Enemies;

namespace Talos.Prototype
{
    public sealed class PrototypeProjectile : MonoBehaviour
    {
        private PrototypeGame game;
        private Vector2 direction;
        private float remaining=1.2f;
        private bool spent;

        public static PrototypeProjectile Spawn(PrototypeGame game,Vector2 at,Vector2 heading)
        {
            var obj=new GameObject("Player bolt"); obj.transform.position=at;
            obj.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(heading.y,heading.x)*Mathf.Rad2Deg);
            obj.transform.localScale=new Vector3(2.5f,1.5f,1);
            var sr=obj.AddComponent<SpriteRenderer>();sr.sprite=game.config.bullet;sr.sharedMaterial=game.config.spriteMaterial;sr.sortingOrder=16;
            var shot=obj.AddComponent<PrototypeProjectile>();shot.game=game;shot.direction=heading.normalized;
            return shot;
        }

        private void FixedUpdate()
        {
            if(spent)return;
            if(game==null || (!game.Playing && game.State!=RoundState.Paused)){Destroy(gameObject);return;}
            if(!game.Playing)return;
            float distance=22*Time.fixedDeltaTime;
            RaycastHit2D nearest=default;float best=float.PositiveInfinity;
            foreach(var hit in Physics2D.CircleCastAll(transform.position,.075f,direction,distance))
            {
                if(hit.collider==null)continue;
                var enemy=hit.collider.GetComponentInParent<EnemyAgent>();
                if((enemy!=null && !enemy.IsDefeated) || hit.collider.gameObject.layer==8)
                    if(hit.distance<best){nearest=hit;best=hit.distance;}
            }
            if(nearest.collider!=null)
            {
                spent=true;
                var hp=nearest.collider.GetComponentInParent<PrototypeEnemyHealth>();
                if(hp!=null)hp.Damage(1);
                PrototypeEffect.Flash(nearest.point,game.config.bullet,game.config.spriteMaterial,new Color(.5f,1f,1f),.12f,3f);
                Destroy(gameObject);return;
            }
            transform.position+=(Vector3)(direction*distance);
            remaining-=Time.fixedDeltaTime;
            if(remaining<=0)Destroy(gameObject);
        }
    }

    public sealed class PrototypeEnemyHealth : MonoBehaviour
    {
        public int Remaining {get;private set;}
        private EnemyAgent agent;
        private SpriteRenderer sprite;
        private float flash;
        public void Initialize(EnemyAgent owner,int health){agent=owner;Remaining=health;sprite=GetComponent<SpriteRenderer>();}
        public void Damage(int amount)
        {
            if(agent==null || agent.IsDefeated || amount<=0)return;
            Remaining=Mathf.Max(0,Remaining-amount);flash=Time.time+.09f;
            if(Remaining==0)agent.Defeat();
        }
        private void Update(){if(sprite!=null)sprite.color=Time.time<flash?new Color(1f,.45f,.45f):Color.white;}
    }

    public sealed class PrototypeEffect : MonoBehaviour
    {
        private SpriteRenderer sprite;
        private Color initial;
        private float time,duration;
        public static void Flash(Vector3 at,Sprite art,Material material,Color color,float lifetime,float scale)
        {
            if(art==null)return;
            var obj=new GameObject("Combat feedback");obj.transform.position=at;obj.transform.localScale=Vector3.one*scale;
            var sr=obj.AddComponent<SpriteRenderer>();sr.sprite=art;sr.sharedMaterial=material;sr.color=color;sr.sortingOrder=9;
            var fx=obj.AddComponent<PrototypeEffect>();fx.sprite=sr;fx.initial=color;fx.duration=lifetime;
        }
        private void Update(){time+=Time.deltaTime;sprite.color=new Color(initial.r,initial.g,initial.b,initial.a*(1-time/duration));if(time>=duration)Destroy(gameObject);}
    }
}
