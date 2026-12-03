using Talos.Abilities;
using UnityEngine;

namespace Talos.Weapons
{
    // A weapon is data: its artwork, normal shot and right-click burst.
    // Adding a weapon does not require another branch in the firing code.
    [CreateAssetMenu(menuName = "Talos/Primary Weapon", fileName = "New Weapon")]
    public class WeaponDefinition : ScriptableObject
    {
        [Header("Name and shop")]
        public string weaponId;
        public string displayName;

        [TextArea]
        public string description;

        [Header("Held weapon")]
        public Sprite sprite;
        public Sprite firingSprite;

        [Header("Attacks")]
        [Tooltip("The same attack settings used by abilities: prefab, damage, spread and cooldown.")]
        public AbilityDefinition primaryAttack;
        public AbilityDefinition burstAttack;

        public bool IsReady()
        {
            return !string.IsNullOrWhiteSpace(weaponId)
                && sprite != null
                && primaryAttack != null
                && primaryAttack.IsReady()
                && primaryAttack.activation == AbilityActivation.KeyPress
                && burstAttack != null
                && burstAttack.IsReady()
                && burstAttack.activation == AbilityActivation.KeyPress;
        }
    }
}
