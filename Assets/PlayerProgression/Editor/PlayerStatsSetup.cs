using System.IO;
using Talos.Progression;
using Talos.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class PlayerStatsSetup
{
    private const string Root = "Assets/PlayerProgression";
    private const string PlayerPath = "Assets/PlayerAbilities/Prefabs/PlayerWithAbilities.prefab";

    [MenuItem("Talos/Progression/Create Missing Stat Assets")]
    public static void CreateAssets()
    {
        Scene scene = SceneManager.GetActiveScene();

        if (EditorApplication.isPlaying || scene.isDirty || scene.path != AbilitySceneSetup.ScenePath)
        {
            throw new System.InvalidOperationException("Open the saved PlayerAbilities scene in Edit Mode first.");
        }

        Directory.CreateDirectory(Root + "/Data/Upgrades");
        AssetDatabase.Refresh();
        ImportIcons();
        string basePath = Root + "/Data/PlayerBaseStats.asset";
        PlayerBaseStats baseline = AssetDatabase.LoadAssetAtPath<PlayerBaseStats>(basePath);

        if (baseline == null)
        {
            baseline = ScriptableObject.CreateInstance<PlayerBaseStats>();
            AssetDatabase.CreateAsset(baseline, basePath);
        }

        StatUpgrade[] catalog =
        {
            Upgrade("Vitality", PlayerStat.MaxHealth, 12f, 5, 0f, "+12 maximum HP per rank. Does not heal automatically."),
            Upgrade("Rapid Fire", PlayerStat.FireRate, 0.1f, 5, 0f, "+10% primary fire rate per rank."),
            Upgrade("Quick Trigger", PlayerStat.ProcRate, 0.1f, 5, 0f, "+10% burst, active ability and passive proc rate per rank."),
            Upgrade("Armor", PlayerStat.DamageReduction, 0.05f, 5, 0f, "Reduce incoming damage by 5% per rank."),
            Upgrade("Recovery", PlayerStat.HealthPerSecond, 1f, 3, 0f, "Recover 1 HP per second per rank while alive."),
            Upgrade("Overdrive", PlayerStat.FireRate, 0.4f, 1, 8f, "+40% primary fire rate for 8 seconds."),
            Upgrade("Guard", PlayerStat.DamageReduction, 0.35f, 1, 8f, "35% damage reduction for 8 seconds.")
        };

        GameObject root = PrefabUtility.LoadPrefabContents(PlayerPath);

        try
        {
            PlayerStats stats = root.GetComponent<PlayerStats>();

            if (stats == null)
            {
                stats = root.AddComponent<PlayerStats>();
                stats.baseStats = baseline;
                stats.catalog = catalog;
                stats.startingSupportSlots = new StatUpgrade[3];
            }

            root.GetComponent<PrototypePlayer>().stats = stats;
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        UnityEngine.Object.FindAnyObjectByType<Talos.Abilities.PlayerHUD>().healthLabel.text = "HP " + baseline.maxHealth + " / " + baseline.maxHealth;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
    }

    private static StatUpgrade Upgrade(string name, PlayerStat stat, float amount, int ranks, float duration, string description)
    {
        string path = Root + "/Data/Upgrades/" + name.Replace(" ", "") + ".asset";
        StatUpgrade upgrade = AssetDatabase.LoadAssetAtPath<StatUpgrade>(path);

        if (upgrade != null)
        {
            if (upgrade.icon == null)
            {
                upgrade.icon = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/" + name.Replace(" ", "") + ".png");
                EditorUtility.SetDirty(upgrade);
            }

            return upgrade;
        }

        upgrade = ScriptableObject.CreateInstance<StatUpgrade>();
        upgrade.upgradeId = name.ToLowerInvariant().Replace(" ", "-");
        upgrade.displayName = name;
        upgrade.description = description;
        upgrade.stat = stat;
        upgrade.amountPerRank = amount;
        upgrade.maxRank = ranks;
        upgrade.durationSeconds = duration;
        upgrade.icon = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/" + name.Replace(" ", "") + ".png");
        AssetDatabase.CreateAsset(upgrade, path);
        return upgrade;
    }

    private static void ImportIcons()
    {
        foreach (string file in Directory.GetFiles(Root + "/Art", "*.png"))
        {
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(file.Replace('\\', '/'));
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
    }
}
