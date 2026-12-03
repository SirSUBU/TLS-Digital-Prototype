using System.IO;
using Talos.Abilities;
using Talos.Prototype;
using Talos.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Optional authoring tool. All results are saved assets, ready to edit normally.
public static class WeaponSetup
{
    private const string Root = "Assets/PlayerWeapons";
    private const string PlayerPath = "Assets/PlayerAbilities/Prefabs/PlayerWithAbilities.prefab";
    private const string HudPath = "Assets/PlayerAbilities/UI/PlayerHUD.prefab";

    [MenuItem("Talos/Weapons/Create Missing Weapon Assets")]
    public static void CreateAssets()
    {
        Scene scene = SceneManager.GetActiveScene();

        if (EditorApplication.isPlaying || scene.isDirty || scene.path != AbilitySceneSetup.ScenePath)
        {
            throw new System.InvalidOperationException("Open the saved PlayerAbilities scene in Edit Mode first.");
        }

        PrototypeGame game = Object.FindAnyObjectByType<PrototypeGame>();
        Directory.CreateDirectory(Root + "/Prefabs/Projectiles");
        Directory.CreateDirectory(Root + "/UI");
        AssetDatabase.Refresh();

        AbilityProjectile bullet = CreateProjectile("Bullet", new[] { game.config.bullet }, new Vector3(2.5f, 1.5f, 1f));
        AbilityProjectile kunai = CreateProjectile("Kunai", ImportFrames("Kunai"), Vector3.one);
        AbilityProjectile shuriken = CreateProjectile("Shuriken", ImportFrames("Shuriken"), Vector3.one);
        AbilityProjectile plasma = LoadProjectile("PlasmaBolt");
        AbilityProjectile missile = LoadProjectile("HeavyMissile");

        WeaponDefinition rifle = CreateWeapon("Rifle", game.config.gun, game.config.gunFlash,
            CreateAttack("Rifle", "Primary", "Rifle Shot", bullet, 1, 22f, 1.2f, 0.16f, 1, 0f, 1),
            CreateAttack("Rifle", "Burst", "Pierce Bolt", plasma, 4, 26f, 1.2f, 3.5f, 1, 0f, 4));

        WeaponDefinition shotgun = CreateWeapon("Shotgun", game.config.shotgun, game.config.shotgunFlash,
            CreateAttack("Shotgun", "Primary", "Shotgun Shot", bullet, 1, 22f, 0.75f, 0.46f, 3, 10f, 1),
            CreateAttack("Shotgun", "Burst", "Flare Fan", missile, 2, 17f, 0.7f, 4.5f, 5, 12f, 1));

        WeaponDefinition stars = CreateWeapon("Shuriken", shuriken.frames[0], shuriken.frames[0],
            CreateAttack("Shuriken", "Primary", "Star Throw", shuriken, 2, 17f, 1.2f, 0.4f, 1, 0f, 2),
            CreateAttack("Shuriken", "Burst", "Star Ring", shuriken, 2, 15f, 1.1f, 5f, 8, 45f, 2));

        WeaponDefinition knives = CreateWeapon("Kunai", kunai.frames[0], kunai.frames[0],
            CreateAttack("Kunai", "Primary", "Kunai Throw", kunai, 1, 27f, 1.1f, 0.22f, 1, 0f, 1),
            CreateAttack("Kunai", "Burst", "Kunai Volley", kunai, 3, 30f, 1.1f, 4f, 3, 7f, 3));

        GameObject playerRoot = PrefabUtility.LoadPrefabContents(PlayerPath);

        try
        {
            PlayerWeapons weapons = playerRoot.GetComponent<PlayerWeapons>();

            if (weapons == null)
            {
                weapons = playerRoot.AddComponent<PlayerWeapons>();
                GameObject muzzle = new GameObject("Weapon Muzzle");
                muzzle.transform.SetParent(playerRoot.transform, false);
                weapons.muzzle = muzzle.transform;
                weapons.catalog = new[] { rifle, shotgun, stars, knives };
                weapons.startingUnlocked = weapons.catalog;
                weapons.slots = new[]
                {
                    new PlayerWeapons.WeaponSlot { key = Key.Digit1, startingWeapon = rifle },
                    new PlayerWeapons.WeaponSlot { key = Key.Digit2, startingWeapon = shotgun }
                };
            }

            playerRoot.GetComponent<PrototypePlayer>().weapons = weapons;
            PrefabUtility.SaveAsPrefabAsset(playerRoot, PlayerPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(playerRoot);
        }

        PlayerWeapons sceneWeapons = game.Player.GetComponent<PlayerWeapons>();
        sceneWeapons.game = game;
        PrefabUtility.RecordPrefabInstancePropertyModifications(sceneWeapons);
        ConfigureHUD(sceneWeapons);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
    }

    private static void ConfigureHUD(PlayerWeapons weapons)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(HudPath);

        try
        {
            PlayerHUD hud = root.GetComponent<PlayerHUD>();
            hud.useWeaponLoadout = true;
            WeaponHUD weaponHud = root.GetComponent<WeaponHUD>();

            if (weaponHud == null)
            {
                weaponHud = root.AddComponent<WeaponHUD>();
            }

            weaponHud.weaponBar = (RectTransform)root.transform.Find("Action Bar/Weapons");
            weaponHud.burstCard = hud.burst;
            weaponHud.slots = weaponHud.weaponBar.GetComponentsInChildren<HudActionSlot>();

            for (int index = 0; index < weaponHud.slots.Length; index++)
            {
                HudActionSlot card = weaponHud.slots[index];
                WeaponSlotDrag drag = card.GetComponent<WeaponSlotDrag>();

                if (drag == null)
                {
                    drag = card.gameObject.AddComponent<WeaponSlotDrag>();
                }

                drag.hud = weaponHud;
                drag.slotIndex = index;
                card.frame.raycastTarget = true;
            }

            string cardPath = Root + "/UI/WeaponSlot.prefab";

            if (AssetDatabase.LoadAssetAtPath<GameObject>(cardPath) == null)
            {
                GameObject card = Object.Instantiate(weaponHud.slots[0].gameObject);
                card.name = "Weapon Slot";
                card.GetComponent<WeaponSlotDrag>().hud = null;
                PrefabUtility.SaveAsPrefabAsset(card, cardPath);
                Object.DestroyImmediate(card);
            }

            weaponHud.slotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(cardPath).GetComponent<HudActionSlot>();
            PrefabUtility.SaveAsPrefabAsset(root, HudPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        WeaponHUD sceneHud = Object.FindAnyObjectByType<WeaponHUD>();
        sceneHud.weapons = weapons;
        sceneHud.SyncSlots();
        PrefabUtility.RecordPrefabInstancePropertyModifications(sceneHud);
    }

    public static Sprite[] ImportFrames(string folder)
    {
        string[] paths = Directory.GetFiles(Root + "/Art/" + folder, "*.png");
        System.Array.Sort(paths, System.StringComparer.Ordinal);
        Sprite[] frames = new Sprite[paths.Length];

        for (int index = 0; index < paths.Length; index++)
        {
            string path = paths[index].Replace('\\', '/');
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

        return frames;
    }

    private static AbilityProjectile LoadProjectile(string name)
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/PlayerAbilities/Prefabs/Projectiles/" + name + ".prefab").GetComponent<AbilityProjectile>();
    }

    private static AbilityProjectile CreateProjectile(string name, Sprite[] frames, Vector3 scale)
    {
        string path = Root + "/Prefabs/Projectiles/" + name + ".prefab";
        GameObject saved = AssetDatabase.LoadAssetAtPath<GameObject>(path);

        if (saved != null)
        {
            return saved.GetComponent<AbilityProjectile>();
        }

        GameObject obj = new GameObject(name, typeof(SpriteRenderer), typeof(AbilityProjectile));
        obj.transform.localScale = scale;
        SpriteRenderer renderer = obj.GetComponent<SpriteRenderer>();
        renderer.sprite = frames[0];
        renderer.sortingOrder = 16;
        renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Enemies/Testing/Generated/EnemyPreviewUnlit.mat");
        AbilityProjectile shot = obj.GetComponent<AbilityProjectile>();
        shot.frames = frames;
        shot.framesPerSecond = 18f;
        shot.hitRadius = 0.09f;
        saved = PrefabUtility.SaveAsPrefabAsset(obj, path);
        Object.DestroyImmediate(obj);
        return saved.GetComponent<AbilityProjectile>();
    }

    private static AbilityDefinition CreateAttack(string weapon, string file, string name,
        AbilityProjectile prefab, int damage, float speed, float lifetime, float cooldown,
        int count, float spread, int targets)
    {
        string folder = Root + "/Data/" + weapon;
        Directory.CreateDirectory(folder);
        AssetDatabase.Refresh();
        string path = folder + "/" + file + ".asset";
        AbilityDefinition attack = AssetDatabase.LoadAssetAtPath<AbilityDefinition>(path);

        if (attack != null)
        {
            return attack;
        }

        attack = ScriptableObject.CreateInstance<AbilityDefinition>();
        attack.abilityId = weapon.ToLowerInvariant() + "-" + file.ToLowerInvariant();
        attack.displayName = name;
        attack.icon = prefab.frames[0];
        attack.projectilePrefab = prefab;
        attack.damage = damage;
        attack.projectileSpeed = speed;
        attack.projectileLifetime = lifetime;
        attack.cooldown = cooldown;
        attack.projectileCount = count;
        attack.angleBetweenProjectiles = spread;
        attack.enemiesPerProjectile = targets;
        AssetDatabase.CreateAsset(attack, path);
        return attack;
    }

    private static WeaponDefinition CreateWeapon(string name, Sprite sprite, Sprite flash,
        AbilityDefinition primary, AbilityDefinition burst)
    {
        string path = Root + "/Data/" + name + "/" + name + ".asset";
        WeaponDefinition weapon = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(path);

        if (weapon != null)
        {
            return weapon;
        }

        weapon = ScriptableObject.CreateInstance<WeaponDefinition>();
        weapon.weaponId = name.ToLowerInvariant();
        weapon.displayName = name;
        weapon.sprite = sprite;
        weapon.firingSprite = flash;
        weapon.primaryAttack = primary;
        weapon.burstAttack = burst;
        AssetDatabase.CreateAsset(weapon, path);
        return weapon;
    }
}
