using System.Collections.Generic;
using Talos.Abilities;
using Talos.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Creates two small passive examples; later tuning happens in the saved assets.
public static class PassiveAbilitySetup
{
    private const string PlayerPath = "Assets/PlayerAbilities/Prefabs/PlayerWithAbilities.prefab";
    private const string DataPath = "Assets/PlayerAbilities/Data/";

    [MenuItem("Talos/Abilities/Create Missing Passive Examples")]
    public static void CreateExamples()
    {
        Scene scene = SceneManager.GetActiveScene();

        if (EditorApplication.isPlaying || scene.isDirty || scene.path != AbilitySceneSetup.ScenePath)
        {
            throw new System.InvalidOperationException("Open the saved PlayerAbilities scene in Edit Mode first.");
        }

        Sprite[] frames = WeaponSetup.ImportFrames("Orbit");
        string prefabPath = "Assets/PlayerAbilities/Prefabs/Projectiles/OrbitGuard.prefab";
        GameObject orbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

        if (orbPrefab == null)
        {
            GameObject orb = new GameObject("Orbit Guard", typeof(SpriteRenderer), typeof(OrbitingProjectile));
            SpriteRenderer renderer = orb.GetComponent<SpriteRenderer>();
            renderer.sprite = frames[0];
            renderer.sortingOrder = 16;
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Enemies/Testing/Generated/EnemyPreviewUnlit.mat");
            orb.GetComponent<OrbitingProjectile>().frames = frames;
            orbPrefab = PrefabUtility.SaveAsPrefabAsset(orb, prefabPath);
            Object.DestroyImmediate(orb);
        }

        AbilityDefinition orbit = AssetDatabase.LoadAssetAtPath<AbilityDefinition>(DataPath + "OrbitGuard.asset");

        if (orbit == null)
        {
            orbit = ScriptableObject.CreateInstance<AbilityDefinition>();
            orbit.abilityId = "orbit-guard";
            orbit.displayName = "Orbit Guard";
            orbit.description = "Three orbs circle the player and damage nearby enemies. No key press needed.";
            orbit.icon = frames[0];
            orbit.activation = AbilityActivation.OrbitWhileEquipped;
            orbit.orbitPrefab = orbPrefab.GetComponent<OrbitingProjectile>();
            orbit.damage = 1;
            AssetDatabase.CreateAsset(orbit, DataPath + "OrbitGuard.asset");
        }

        AbilityDefinition echo = AssetDatabase.LoadAssetAtPath<AbilityDefinition>(DataPath + "EchoShot.asset");

        if (echo == null)
        {
            AbilityDefinition source = AssetDatabase.LoadAssetAtPath<AbilityDefinition>(DataPath + "ScatterPulse.asset");
            echo = Object.Instantiate(source);
            echo.abilityId = "echo-shot";
            echo.displayName = "Echo Shot";
            echo.description = "An extra violet shot follows primary fire, at most once every 0.8 seconds.";
            echo.activation = AbilityActivation.WithPrimaryFire;
            echo.projectileCount = 1;
            echo.damage = 1;
            echo.projectileSpeed = 18f;
            echo.projectileLifetime = 1.2f;
            echo.cooldown = 0.8f;
            AssetDatabase.CreateAsset(echo, DataPath + "EchoShot.asset");
        }

        GameObject root = PrefabUtility.LoadPrefabContents(PlayerPath);

        try
        {
            PlayerAbilities abilities = root.GetComponent<PlayerAbilities>();
            abilities.catalog = AddAbility(abilities.catalog, orbit);
            abilities.catalog = AddAbility(abilities.catalog, echo);
            abilities.startingUnlocked = AddAbility(abilities.startingUnlocked, orbit);
            abilities.startingUnlocked = AddAbility(abilities.startingUnlocked, echo);

            // Use the reserved slot for Orbit Guard, then append a slot for Echo.
            // Existing team changes are left alone when this tool is run again.
            List<PlayerAbilities.AbilitySlot> slots = new List<PlayerAbilities.AbilitySlot>(abilities.slots);
            AddStartingSlot(slots, orbit, Key.F);
            AddStartingSlot(slots, echo, Key.G);
            abilities.slots = slots.ToArray();

            PlayerPassiveAbilities passives = root.GetComponent<PlayerPassiveAbilities>();

            if (passives == null)
            {
                passives = root.AddComponent<PlayerPassiveAbilities>();
                GameObject effects = new GameObject("Passive Effects");
                effects.transform.SetParent(root.transform, false);
                passives.effectsParent = effects.transform;
            }

            passives.abilities = abilities;
            passives.weapons = root.GetComponent<PlayerWeapons>();
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        PlayerHUD hud = Object.FindAnyObjectByType<PlayerHUD>();
        hud.SyncAbilitySlots();
        PrefabUtility.RecordPrefabInstancePropertyModifications(hud);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
    }

    private static AbilityDefinition[] AddAbility(AbilityDefinition[] original, AbilityDefinition ability)
    {
        List<AbilityDefinition> result = new List<AbilityDefinition>(original);

        if (!result.Contains(ability))
        {
            result.Add(ability);
        }

        return result.ToArray();
    }

    private static void AddStartingSlot(List<PlayerAbilities.AbilitySlot> slots, AbilityDefinition ability, Key key)
    {
        foreach (PlayerAbilities.AbilitySlot slot in slots)
        {
            if (slot.startingAbility == ability)
            {
                return;
            }
        }

        foreach (PlayerAbilities.AbilitySlot slot in slots)
        {
            if (slot.startingAbility == null)
            {
                slot.startingAbility = ability;
                slot.label = ability.displayName;
                return;
            }
        }

        slots.Add(new PlayerAbilities.AbilitySlot
        {
            label = ability.displayName,
            key = key,
            startingAbility = ability
        });
    }
}
