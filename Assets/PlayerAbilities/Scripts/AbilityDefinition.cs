using UnityEngine;

namespace Talos.Abilities
{
    // One saved asset describes one ability. Runtime ownership and cooldowns belong
    // to PlayerAbilities, so two players never share those changing values.
    [CreateAssetMenu(menuName = "Talos/Player Ability", fileName = "New Ability")]
    public sealed class AbilityDefinition : ScriptableObject
    {
        [Header("Shop and HUD")]
        [Tooltip("A stable name for the shop to look up, such as heavy-missile.")]
        public string abilityId;
        public string displayName;
        [TextArea] public string description;
        public Sprite icon;

        [Header("Attack")]
        public AbilityProjectile projectilePrefab;
        [Min(1)] public int damage = 1;
        [Min(0.1f)] public float projectileSpeed = 15f;
        [Min(0.1f)] public float projectileLifetime = 1.5f;
        [Min(0.1f)] public float cooldown = 3f;

        [Header("Spread and piercing")]
        [Min(1)] public int projectileCount = 1;
        [Range(0f, 45f)] public float angleBetweenProjectiles = 10f;
        [Tooltip("Each projectile can damage this many different enemies before disappearing.")]
        [Min(1)] public int enemiesPerProjectile = 1;

        // An unconfigured template is allowed in the project, but cannot be equipped.
        public bool IsReady()
        {
            return !string.IsNullOrWhiteSpace(abilityId) && projectilePrefab != null;
        }
    }
}
