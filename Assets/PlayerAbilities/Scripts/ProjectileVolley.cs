using System.Collections.Generic;
using Talos.Prototype;
using UnityEngine;

namespace Talos.Abilities
{
    // Weapons and abilities use this same spread calculation and projectile prefab.
    public static class ProjectileVolley
    {
        public static void Fire(PrototypeGame game, AbilityDefinition attack,
            Vector3 origin, Vector2 direction, float muzzleDistance,
            List<AbilityProjectile> spawnedShots)
        {
            direction.Normalize();
            int count = Mathf.Max(1, attack.projectileCount);
            float middle = (count - 1) * 0.5f;

            for (int index = 0; index < count; index++)
            {
                float angle = (index - middle) * attack.angleBetweenProjectiles;
                Vector2 heading = Quaternion.Euler(0f, 0f, angle) * direction;
                Vector3 position = origin + (Vector3)(heading * muzzleDistance);

                AbilityProjectile shot = Object.Instantiate(attack.projectilePrefab, position, Quaternion.identity);
                shot.Launch(game, attack, heading);
                spawnedShots.Add(shot);
            }
        }
    }
}
