using System;
using Talos.Prototype;
using UnityEngine;

namespace Talos.Progression
{
    // A saved prefab supplies the artwork. Collection uses distance so it does
    // not interfere with bullets or enemy collision layers.
    public class HealthPickup : MonoBehaviour
    {
        [Min(1)]
        public int healing = 12;
        [Min(0.1f)]
        public float collectionRadius = 0.7f;
        [Min(1f)]
        public float lifetime = 45f;
        public event Action<HealthPickup> Removed;

        private PrototypeGame game;
        private LayerMask walls;
        private float expiresAt;
        private bool collected;

        public void Initialize(PrototypeGame run, LayerMask blockingLayers)
        {
            game = run;
            walls = blockingLayers;
            expiresAt = Time.time + lifetime;
        }

        private void Update()
        {
            if (game == null || !game.Playing || collected)
            {
                return;
            }

            if (Time.time >= expiresAt)
            {
                Destroy(gameObject);
                return;
            }

            PrototypePlayer player = game.Player;
            if (player.Health <= 0 || player.Health >= player.MaximumHealth)
            {
                return; // A full-health player can save the pack for later.
            }

            Vector2 position = transform.position;
            Vector2 playerPosition = player.transform.position;
            if ((playerPosition - position).sqrMagnitude > collectionRadius * collectionRadius)
            {
                return;
            }

            if (Physics2D.Linecast(position, playerPosition, walls).collider != null)
            {
                return;
            }

            collected = true;
            player.Heal(healing);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            Removed?.Invoke(this);
        }
    }
}
