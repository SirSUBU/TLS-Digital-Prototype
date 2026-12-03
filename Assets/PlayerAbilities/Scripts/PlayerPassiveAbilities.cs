using System.Collections.Generic;
using Talos.Prototype;
using Talos.Weapons;
using UnityEngine;

namespace Talos.Abilities
{
    // Keeps passive effects in sync with equipped abilities. Moving a passive
    // between slots keeps the same effect instead of spawning it again.
    public class PlayerPassiveAbilities : MonoBehaviour
    {
        public PlayerAbilities abilities;
        public PlayerWeapons weapons;
        public Transform effectsParent;

        private readonly Dictionary<AbilityDefinition, List<OrbitingProjectile>> orbiters =
            new Dictionary<AbilityDefinition, List<OrbitingProjectile>>();

        private void Start()
        {
            if (abilities == null || effectsParent == null || abilities.game == null)
            {
                Debug.LogError("Assign Abilities and Passive Effects on Player Passive Abilities.", this);
                enabled = false;
                return;
            }

            abilities.LoadoutChanged += RefreshPassives;
            abilities.game.StateChanged += OnRoundStateChanged;

            if (weapons != null)
            {
                weapons.PrimaryFired += abilities.FireWithPrimary;
            }

            RefreshPassives();
        }

        private void OnRoundStateChanged(RoundState state)
        {
            RefreshPassives();
        }

        private void RefreshPassives()
        {
            HashSet<AbilityDefinition> wanted = new HashSet<AbilityDefinition>();
            RoundState state = abilities.game.State;

            if (state == RoundState.Playing || state == RoundState.Paused)
            {
                for (int slot = 0; slot < abilities.SlotCount; slot++)
                {
                    AbilityDefinition ability = abilities.GetEquipped(slot);

                    if (ability != null && ability.activation == AbilityActivation.OrbitWhileEquipped && ability.IsReady())
                    {
                        wanted.Add(ability);
                    }
                }
            }

            // Copy keys before removing entries from the dictionary.
            List<AbilityDefinition> existing = new List<AbilityDefinition>(orbiters.Keys);

            foreach (AbilityDefinition ability in existing)
            {
                if (!wanted.Contains(ability))
                {
                    RemoveOrbiters(ability);
                }
            }

            foreach (AbilityDefinition ability in wanted)
            {
                if (!orbiters.ContainsKey(ability))
                {
                    CreateOrbiters(ability);
                }
            }
        }

        private void CreateOrbiters(AbilityDefinition ability)
        {
            List<OrbitingProjectile> effects = new List<OrbitingProjectile>();
            int count = Mathf.Max(1, ability.orbitCount);

            for (int index = 0; index < count; index++)
            {
                OrbitingProjectile orb = Instantiate(ability.orbitPrefab, effectsParent);
                orb.name = ability.displayName + " " + (index + 1);
                orb.Initialize(abilities.game, transform, ability, index * 360f / count);
                effects.Add(orb);
            }

            orbiters.Add(ability, effects);
        }

        private void RemoveOrbiters(AbilityDefinition ability)
        {
            foreach (OrbitingProjectile orb in orbiters[ability])
            {
                if (orb != null)
                {
                    Destroy(orb.gameObject);
                }
            }

            orbiters.Remove(ability);
        }

        private void OnDestroy()
        {
            if (abilities != null)
            {
                abilities.LoadoutChanged -= RefreshPassives;

                if (abilities.game != null)
                {
                    abilities.game.StateChanged -= OnRoundStateChanged;
                }

                if (weapons != null)
                {
                    weapons.PrimaryFired -= abilities.FireWithPrimary;
                }
            }

            List<AbilityDefinition> remaining = new List<AbilityDefinition>(orbiters.Keys);

            foreach (AbilityDefinition ability in remaining)
            {
                RemoveOrbiters(ability);
            }
        }
    }
}
