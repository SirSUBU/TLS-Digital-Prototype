using System;
using System.IO;
using Talos.Abilities;
using UnityEditor;
using UnityEngine;

// An optional authoring tool. The generated assets are committed, so teammates
// can open their prefabs and data directly without running this tool.
public static class AbilityAssetsSetup
{
    public const string Root = "Assets/PlayerAbilities";

    [MenuItem("Talos/Abilities/Create Missing Ability Assets")]
    public static void CreateAssets()
    {
        AssetDatabase.Refresh();
        Directory.CreateDirectory(Root + "/Prefabs/Projectiles");
        Directory.CreateDirectory(Root + "/Data");
        AssetDatabase.Refresh();

        CreateAbility("PlasmaBolt", "plasma-bolt", "Plasma Bolt",
            "A fast bolt that pierces up to three enemies.", 2, 23f, 1.4f, 2.5f, 1, 0f, 3);
        CreateAbility("ScatterPulse", "scatter-pulse", "Scatter Pulse",
            "Five close-range projectiles spread across a cone.", 1, 18f, 0.75f, 4f, 5, 12f, 1);
        CreateAbility("HeavyMissile", "heavy-missile", "Heavy Missile",
            "A slow, powerful straight shot. No homing or area damage.", 8, 10f, 2.2f, 5f, 1, 0f, 1);

        AssetDatabase.SaveAssets();
        Debug.Log("Ability artwork, projectile prefabs and definitions are ready in Assets/PlayerAbilities.");
    }

    private static void CreateAbility(string folder, string id, string title, string description,
        int damage, float speed, float lifetime, float cooldown, int count, float spread, int targets)
    {
        string[] files = Directory.GetFiles(Root + "/Art/" + folder, "*.png");
        Array.Sort(files, StringComparer.Ordinal);
        Sprite[] frames = new Sprite[files.Length];

        for (int index = 0; index < files.Length; index++)
        {
            string path = files[index].Replace('\\', '/');
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            frames[index] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        string prefabPath = Root + "/Prefabs/Projectiles/" + folder + ".prefab";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

        // Do not overwrite a teammate's later tuning when this menu is run again.
        if (prefab == null)
        {
            GameObject projectile = new GameObject(title);
            SpriteRenderer renderer = projectile.AddComponent<SpriteRenderer>();
            renderer.sprite = frames[0];
            renderer.sortingOrder = 16;
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/Enemies/Testing/Generated/EnemyPreviewUnlit.mat");

            AbilityProjectile behavior = projectile.AddComponent<AbilityProjectile>();
            behavior.frames = frames;
            behavior.framesPerSecond = 18f;
            prefab = PrefabUtility.SaveAsPrefabAsset(projectile, prefabPath);
            UnityEngine.Object.DestroyImmediate(projectile);
        }

        string dataPath = Root + "/Data/" + folder + ".asset";

        if (AssetDatabase.LoadAssetAtPath<AbilityDefinition>(dataPath) != null)
        {
            return;
        }

        AbilityDefinition ability = ScriptableObject.CreateInstance<AbilityDefinition>();
        ability.abilityId = id;
        ability.displayName = title;
        ability.description = description;
        ability.icon = frames[0];
        ability.projectilePrefab = prefab.GetComponent<AbilityProjectile>();
        ability.damage = damage;
        ability.projectileSpeed = speed;
        ability.projectileLifetime = lifetime;
        ability.cooldown = cooldown;
        ability.projectileCount = count;
        ability.angleBetweenProjectiles = spread;
        ability.enemiesPerProjectile = targets;
        AssetDatabase.CreateAsset(ability, dataPath);
    }
}
