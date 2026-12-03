using System;
using UnityEngine;

namespace Talos.Enemies
{
    // Attach to the future player root and subscribe from its health system.
    // A hit is a notification, not a health or damage calculation.
    [DisallowMultipleComponent]
    public sealed class EnemyTarget : MonoBehaviour
    {
        [SerializeField]
        private Collider2D bodyCollider;
        public bool IsTargetable { get; set; } = true;

        public Collider2D BodyCollider
        {
            get
            {
                return bodyCollider;
            }
        }

        public event Action<EnemyKind, EnemyAgent, Vector2> HitRequested;

        private void Awake()
        {
            if (bodyCollider == null)
            {
                bodyCollider = GetComponentInChildren<Collider2D>();
            }
        }

        public void RequestHit(EnemyKind kind, EnemyAgent source, Vector2 point)
        {
            if (IsTargetable && isActiveAndEnabled)
            {
                HitRequested?.Invoke(kind, source, point);
            }
        }
    }
}
