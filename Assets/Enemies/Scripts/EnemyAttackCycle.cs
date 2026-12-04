using UnityEngine;

namespace Talos.Enemies
{
    // Optional behavior for an enemy that alternates walking, a radial volley,
    // and a close-range attack. The enemy label does not choose this behavior.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyAgent))]
    public class EnemyAttackCycle : MonoBehaviour
    {
        [Header("Close-range animation")]
        public AnimationClip closeRangeClip;
        public string closeRangeState = "Base Layer.AttackB";
        [Header("Walking between radial attacks")]
        [Min(0.1f)]
        public float stepDistance = 0.55f;
        [Min(1)]
        public int minimumSteps = 12;
        [Min(1)]
        public int maximumSteps = 16;
        [Header("Projectiles")]
        [Min(1)]
        public int ringCount = 12;
        [Min(0.1f)]
        public float ringRadius = 1.65f;
        public Vector2 closeRangeMuzzle = new Vector2(-0.71875f, 1.3125f);
        private EnemyAgent enemy;
        private SpriteRenderer artwork;
        private bool closeRangeAttack;
        private bool wasWalking;
        private Vector2 previousPosition;
        private float distanceRemaining;

        public bool ReadyForRadialAttack
        {
            get
            {
                return distanceRemaining <= 0f;
            }
        }

        private void Awake()
        {
            enemy = GetComponent<EnemyAgent>();
            artwork = GetComponent<SpriteRenderer>();
            ResetWalk();
        }

        // Count actual distance traveled, so animation speed does not affect
        // how often a radial attack happens.
        public void TrackWalking(Vector2 position, bool walking)
        {
            if (wasWalking)
            {
                distanceRemaining -= Vector2.Distance(position, previousPosition);
            }

            previousPosition = position;
            wasWalking = walking;
        }

        public void BeginAttack(bool inCloseRange, ref AnimationClip clip, ref int state)
        {
            closeRangeAttack = inCloseRange && closeRangeClip != null;
            if (closeRangeAttack)
            {
                clip = closeRangeClip;
                state = Animator.StringToHash(closeRangeState);
            }
            else
            {
                ResetWalk();
            }
        }

        private void ResetWalk()
        {
            int minimum = Mathf.Max(1, minimumSteps);
            int steps = Random.Range(minimum, Mathf.Max(minimum, maximumSteps) + 1);
            distanceRemaining = Mathf.Max(0.1f, stepDistance) * steps;
            wasWalking = false;
        }

        // EnemyAgent calls this on its configured impact frame. Both attack
        // animations finish before the shared state machine resumes movement.
        public void DeliverAttack()
        {
            if (enemy.Target == null)
            {
                return;
            }

            if (closeRangeAttack)
            {
                Vector2 offset = closeRangeMuzzle;
                if (artwork.flipX)
                {
                    offset.x = -offset.x;
                }

                Vector2 muzzle = transform.TransformPoint(offset);
                Vector2 heading = ((Vector2)enemy.Target.transform.position - muzzle).normalized;
                enemy.LaunchProjectile(muzzle, heading);
                return;
            }

            int count = Mathf.Max(1, ringCount);
            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2f / count;
                Vector2 heading = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 position = (Vector2)transform.position + heading * ringRadius;
                enemy.LaunchProjectile(position, heading);
            }
        }
    }
}
