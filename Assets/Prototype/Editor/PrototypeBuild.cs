using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Talos.Enemies;
using Talos.Prototype;

public static class PrototypeBuild
{
    private const string Root = "Assets/Prototype";
    public const string ScenePath = Root + "/Scenes/Prototype.unity";

    // Optional Editor tool: rebuild the saved prototype scene from scratch.
    // This replaces scene setup, so normal teammates should just open the scene.
    [MenuItem("Talos/Prototype/Rebuild Playable Prototype")]
    public static void Generate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Exit Play Mode first.");
        }

        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        if (!Application.isBatchMode && File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Rebuild generated prototype?", "This replaces Prototype.unity and its generated configuration. Normal play does not require rebuilding.", "Rebuild", "Cancel"))
        {
            return;
        }

        AssetDatabase.Refresh();
        ImportArtwork();

        // Keep Uzziel's committed artwork, animation GUIDs and tuned prefabs.
        // Generation is only a fallback for an intentionally incomplete setup.
        if (!File.Exists("Assets/Enemies/Prefabs/MeleeEnemy.prefab") || !File.Exists("Assets/Enemies/Prefabs/RangedEnemy.prefab"))
        {
            EnemyPrototypeBuilder.Build();
        }

        EnsureFolder(Root + "/Scenes");
        EnsureFolder(Root + "/Data");
        string configPath = Root + "/Data/PrototypeConfig.asset";
        var config = AssetDatabase.LoadAssetAtPath<PrototypeConfig>(configPath);

        if (config == null)
        {
            config = ScriptableObject.CreateInstance<PrototypeConfig>();
            AssetDatabase.CreateAsset(config, configPath);
        }

        config.idle = Frames("Idle");
        config.run = Frames("Run");
        config.dash = Frames("Dash");
        config.death = Frames("Death");
        config.gun = Need<Sprite>(Root + "/Art/Weapons/MachineGun_1.png");
        config.gunFlash = Need<Sprite>(Root + "/Art/Weapons/MachineGun_2.png");
        config.shotgun = Need<Sprite>(Root + "/Art/Weapons/Shotgun_01.png");
        config.shotgunFlash = Need<Sprite>(Root + "/Art/Weapons/Shotgun_02.png");
        config.bullet = Need<Sprite>(Root + "/Art/Weapons/Bullet-MachineGun.png");
        config.melee = Need<GameObject>("Assets/Enemies/Prefabs/MeleeEnemy.prefab").GetComponent<EnemyAgent>();
        config.ranged = Need<GameObject>("Assets/Enemies/Prefabs/RangedEnemy.prefab").GetComponent<EnemyAgent>();
        config.flamer = Need<GameObject>("Assets/Enemies/Prefabs/EliteFlameEnemy.prefab").GetComponent<EnemyAgent>();
        config.miniDrone = Need<GameObject>("Assets/Enemies/Prefabs/MiniDroneEnemy.prefab").GetComponent<EnemyAgent>();
        config.specialWalker = Need<GameObject>("Assets/Enemies/Prefabs/HeavyWalkerEnemy.prefab").GetComponent<EnemyAgent>();
        config.ranged.projectilePrefab.blockingLayers = 1 << 8;
        EditorUtility.SetDirty(config.ranged.projectilePrefab);
        config.spriteMaterial = Need<Material>("Assets/Enemies/Testing/Generated/EnemyPreviewUnlit.mat");
        config.panel = Need<Texture2D>(Root + "/UI/DarkPanel.png");
        config.healthFrame = Need<Texture2D>(Root + "/UI/Hud_Lifebar A_1.png");
        config.healthFill = Need<Texture2D>(Root + "/UI/Hud_Lifebar A_2.png");
        config.slot = Need<Texture2D>(Root + "/UI/Hud_Square_1.png");
        config.selectedSlot = Need<Texture2D>(Root + "/UI/Hud_Square_2.png");
        config.font = Need<Font>(Root + "/UI/PixelDroid-Regular.otf");
        config.roundSeconds = 120;
        EditorUtility.SetDirty(config);

        // Build and save the scene only after its data references are ready.
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var game = new GameObject("Game Manager").AddComponent<PrototypeGame>();
        game.config = config;
        CreateSceneObjects(game);

        if (!EditorSceneManager.SaveScene(scene, ScenePath))
        {
            throw new Exception("Could not save prototype scene.");
        }

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(ScenePath, true)
        };
        PlayerSettings.productName = "Talos - The Last Stand";
        PlayerSettings.companyName = "Cheese Studio";
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        VerifyAssets();
        Debug.Log("[Talos] Portable prototype generated: " + ScenePath);
    }

    // One-time migration for the original single-object scene. This is not
    // part of normal gameplay and does not run when someone presses Play.
    public static void UpgradeToEditableScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new Exception("Exit Play Mode first.");
        }

        Scene scene = SceneManager.GetActiveScene();

        if (scene.path != ScenePath || scene.isDirty)
        {
            throw new Exception("Open the saved Prototype scene first.");
        }

        var roots = scene.GetRootGameObjects();

        if (roots.Length != 1 || !roots[0].TryGetComponent<PrototypeGame>(out var game) || game.player != null)
        {
            throw new Exception("This upgrade only applies to the original single-object prototype scene.");
        }

        game.name = "Game Manager";
        CreateSceneObjects(game);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();

        if (!EditorSceneManager.SaveScene(scene))
        {
            throw new Exception("Could not save the editable scene.");
        }

        VerifyAssets();
        Selection.activeGameObject = UnityEngine.Object.FindFirstObjectByType<PrototypeGame>().player.gameObject;

        if (SceneView.lastActiveSceneView != null)
        {
            SceneView.lastActiveSceneView.in2DMode = true;
            SceneView.lastActiveSceneView.Frame(new Bounds(Vector3.zero, new Vector3(30, 18, 1)), false);
        }

        Debug.Log("[Talos] Player, camera, arena, spawner and HUD are now saved in the scene.");
    }

    // Create and connect the objects that should exist BEFORE Play: arena,
    // camera, player prefab, spawner, and HUD. Saving the scene keeps these references.
    private static void CreateSceneObjects(PrototypeGame game)
    {
        var config = game.config;
        var arena = new GameObject("Arena");
        var floorSprite = SavedFloorSprite();
        var floor = new GameObject("Floor");
        floor.transform.SetParent(arena.transform, false);
        var floorRenderer = floor.AddComponent<SpriteRenderer>();
        floorRenderer.sprite = floorSprite;
        floorRenderer.sharedMaterial = config.spriteMaterial;
        floorRenderer.drawMode = SpriteDrawMode.Tiled;
        floorRenderer.size = new Vector2(PrototypeGame.ArenaWidth, PrototypeGame.ArenaHeight);
        floorRenderer.sortingOrder = -20;

        // Enemies use this rectangle to choose valid spawn positions.
        var area = new GameObject("Spawn Area").AddComponent<EnemySpawnArea>();
        area.transform.SetParent(arena.transform, false);
        area.size = floorRenderer.size;

        CreateWall(arena.transform,
            "North Wall",
            new Vector2(0, 18.5f),
            new Vector2(46, 1),
            floorSprite,
            config);
        CreateWall(arena.transform,
            "South Wall",
            new Vector2(0, -18.5f),
            new Vector2(46, 1),
            floorSprite,
            config);
        CreateWall(arena.transform,
            "East Wall",
            new Vector2(22.5f, 0),
            new Vector2(1, 36),
            floorSprite,
            config);
        CreateWall(arena.transform,
            "West Wall",
            new Vector2(-22.5f, 0),
            new Vector2(1, 36),
            floorSprite,
            config);

        // Orthographic camera for the top-down 2D view.
        var cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        var camera = cameraObject.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 7.5f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.035f, 0.065f, 0.09f);
        camera.transform.position = new Vector3(0, 0, -10);
        cameraObject.AddComponent<AudioListener>();

        // Player physics, damage target and artwork all belong to one prefab.
        var playerObject = new GameObject("Player");
        var body = playerObject.AddComponent<Rigidbody2D>();
        body.gravityScale = 0;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;

        var collider = playerObject.AddComponent<CircleCollider2D>();
        collider.radius = 0.31f;

        var target = playerObject.AddComponent<EnemyTarget>();
        var targetData = new SerializedObject(target);
        targetData.FindProperty("bodyCollider").objectReferenceValue = collider;
        targetData.ApplyModifiedPropertiesWithoutUndo();

        var playerRenderer = playerObject.AddComponent<SpriteRenderer>();
        playerRenderer.sprite = config.idle[0];
        playerRenderer.sharedMaterial = config.spriteMaterial;
        playerRenderer.sortingOrder = 10;

        // The weapon is a child so it follows the player automatically.
        var weapon = new GameObject("Weapon");
        weapon.transform.SetParent(playerObject.transform, false);
        weapon.transform.localPosition = new Vector3(0.15f, 0.02f, 0);
        var weaponRenderer = weapon.AddComponent<SpriteRenderer>();
        weaponRenderer.sprite = config.gun;
        weaponRenderer.sharedMaterial = config.spriteMaterial;
        weaponRenderer.sortingOrder = 11;

        var player = playerObject.AddComponent<PrototypePlayer>();
        player.weaponRenderer = weaponRenderer;

        EnsureFolder(Root + "/Prefabs");
        PrefabUtility.SaveAsPrefabAssetAndConnect(playerObject,
            Root + "/Prefabs/Player.prefab",
            InteractionMode.AutomatedAction);

        // The round manager starts spawning after the player dismisses the prompt.
        var spawner = new GameObject("Enemy Spawner").AddComponent<EnemySpawner>();
        spawner.startOnPlay = false;
        spawner.target = target;
        spawner.playerCamera = camera;
        spawner.spawnArea = area;
        spawner.meleePrefab = config.melee;
        spawner.rangedPrefab = config.ranged;
        spawner.flamerPrefab = config.flamer;
        spawner.miniDronePrefab = config.miniDrone;
        spawner.specialWalkerPrefab = config.specialWalker;
        spawner.initialMin = 4;
        spawner.initialMax = 5;
        spawner.maxAlive = 10;
        spawner.refillThreshold = 8;
        spawner.spawnInterval = 0.4f;
        spawner.blockedSpawnLayers = 1 << 8;

        // Save references so the runtime scripts can use these scene objects.
        new GameObject("HUD").AddComponent<PrototypeHUD>().game = game;
        game.player = player;
        game.spawner = spawner;
        game.view = camera;
        EditorUtility.SetDirty(game);
    }

    // Load the saved grid sprite, or create it once if it is missing.
    // Keeping it as an asset makes the floor visible in Scene view.
    private static Sprite SavedFloorSprite()
    {
        string path = Root + "/Data/ArenaGrid.asset";
        var existing = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();

        if (existing != null)
        {
            return existing;
        }

        // Persist the exact simple grid previously made in Awake, so Scene view
        // can display it before Play without a preview script or duplicate world.
        var texture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        texture.name = "Arena Grid";
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Repeat;

        for (int y = 0; y < 32; y++)
        {
            for (int x = 0; x < 32; x++)
            {
                texture.SetPixel(x,
                    y,
                    x == 0 || y == 0 ? new Color(0.08f, 0.14f, 0.17f) : new Color(0.035f, 0.065f, 0.09f));
            }
        }

        texture.Apply();
        AssetDatabase.CreateAsset(texture, path);
        var sprite = Sprite.Create(texture,
            new Rect(0, 0, 32, 32),
            new Vector2(0.5f, 0.5f),
            32,
            0,
            SpriteMeshType.FullRect);
        sprite.name = "Arena Grid Sprite";
        AssetDatabase.AddObjectToAsset(sprite, texture);
        AssetDatabase.SaveAssets();
        return sprite;
    }

    // Create one visible boundary with a 2D collider. Layer 8 is the wall
    // layer used by the bullet collision checks.
    private static void CreateWall(Transform parent,
        string name,
        Vector2 at,
        Vector2 size,
        Sprite sprite,
        PrototypeConfig config)
    {
        var wall = new GameObject(name);
        wall.layer = 8;
        wall.transform.SetParent(parent, false);
        wall.transform.localPosition = at;
        wall.AddComponent<BoxCollider2D>().size = size;
        var renderer = wall.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = config.spriteMaterial;
        renderer.drawMode = SpriteDrawMode.Tiled;
        renderer.size = size;
        renderer.color = new Color(0.3f, 0.8f, 1f);
        renderer.sortingOrder = -10;
    }

    // Convenience entry point for the optional automated build workflow.
    public static void GenerateAndBuild()
    {
        Generate();
        BuildWindows();
    }

    // Build the saved scene for Windows. This is Editor tooling, not runtime code.
    public static void BuildWindows()
    {
        VerifyAssets();
        string output = Arg("-prototypeBuild") ?? "Builds/Windows/Talos.exe";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
        var options = new BuildPlayerOptions();
        options.scenes = new[] { ScenePath };
        options.locationPathName = output;
        options.target = BuildTarget.StandaloneWindows64;
        options.options = BuildOptions.None;

        var report = BuildPipeline.BuildPlayer(options);

        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new Exception("Build failed: " + report.summary.result);
        }

        Debug.Log("[Talos] Build succeeded: " + output);
    }

    // Read-only validation for teammates: unlike Rebuild, this does not regenerate the scene.
    [MenuItem("Talos/Prototype/Validate Playable Prototype")]
    public static void ValidateFromMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        VerifyAssets();
    }

    // Optional build-time checks for missing artwork and scene references.
    // Normal play does not need to call this.
    public static void VerifyAssets()
    {
        var config = Need<PrototypeConfig>(Root + "/Data/PrototypeConfig.asset");

        if (config.idle.Length < 1 || config.run.Length < 2 || config.dash.Length < 2 || config.death.Length < 2)
        {
            throw new Exception("Player frames missing.");
        }

        foreach (var array in new[] { config.idle, config.run, config.dash, config.death })
        {
            if (array.Any(x => x == null))
            {
                throw new Exception("Player animation has null frames.");
            }
        }

        if (config.melee == null || config.ranged == null || config.flamer == null || config.miniDrone == null || config.specialWalker == null || config.bullet == null || config.font == null)
        {
            throw new Exception("Core references missing.");
        }

        foreach (var enemy in new[] { config.melee, config.ranged, config.flamer, config.miniDrone, config.specialWalker })
        {
            if (enemy.GetComponent<SpriteRenderer>().sprite == null)
            {
                throw new Exception("Enemy sprite missing: " + enemy.name);
            }

            var controller = enemy.GetComponent<Animator>().runtimeAnimatorController;

            if (controller == null)
            {
                throw new Exception("Enemy animator missing: " + enemy.name);
            }

            foreach (var clip in controller.animationClips)
            {
                foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                {
                    if (AnimationUtility.GetObjectReferenceCurve(clip, binding).Any(frame => frame.value == null))
                    {
                        throw new Exception("Missing animation artwork: " + clip.name);
                    }
                }
            }
        }

        foreach (string path in AssetDatabase.GetDependencies(ScenePath, true))
        {
            if (!path.StartsWith("Assets/"))
            {
                continue;
            }

            if (!File.Exists(path))
            {
                throw new Exception("Missing scene dependency: " + path);
            }

            if (!File.Exists(path + ".meta"))
            {
                throw new Exception("Missing metadata: " + path);
            }
        }

        EditorSceneManager.OpenScene(ScenePath);
        var game = UnityEngine.Object.FindFirstObjectByType<PrototypeGame>();

        if (game == null || game.player == null || game.view == null || game.spawner == null || game.player.weaponRenderer == null || game.spawner.spawnArea == null)
        {
            throw new Exception("The scene must contain the saved player, camera and configured spawner.");
        }

        if (game.player.GetComponent<SpriteRenderer>().sprite == null)
        {
            throw new Exception("Player must have a visible sprite before Play.");
        }

        foreach (var obj in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
        {
            if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(obj) > 0)
            {
                throw new Exception("Missing script on " + obj.name);
            }
        }

        Debug.Log("[Talos] Asset and scene dependency validation passed.");
    }

    // Apply the sprite import settings used by this prototype. The custom
    // Hero2 pivot centers its visible body on the player collider.
    private static void ImportArtwork()
    {
        foreach (string path in Directory.GetFiles(Root, "*.png", SearchOption.AllDirectories))
        {
            string normalized = path.Replace('\\', '/');
            var importer = (TextureImporter)AssetImporter.GetAtPath(normalized);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;

            if (normalized.Contains("/Art/Player/"))
            {
                // Hero2's body sits left/below the center of its 40x50 canvas.
                // Keep the visible torso centered on the player collider and gun.
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = new Vector2(11f / 40f, 15f / 50f);
                importer.SetTextureSettings(settings);
            }

            importer.SaveAndReimport();
        }
    }

    // Load animation images in numerical order (frame 2 before frame 10).
    private static Sprite[] Frames(string name)
    {
        string folder = Root + "/Art/Player/" + name;
        string[] paths = Directory.GetFiles(folder, "*.png");

        // Read the number at the end of each filename, then sort by that number.
        // OrderBy returns the paths in order; Select loads a sprite for each path.
        return paths
            .OrderBy(path => int.Parse(Regex.Match(Path.GetFileNameWithoutExtension(path), @"(\d+)$").Value))
            .Select(path => Need<Sprite>(path.Replace('\\', '/')))
            .ToArray();
    }

    // Load a required asset. T is the requested Unity type, such as Sprite or Font.
    private static T Need<T>(string path)
        where T : UnityEngine.Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);

        if (asset == null)
        {
            throw new Exception("Missing project asset: " + path);
        }

        return asset;
    }

    // Create parent folders first, then the requested folder if it is missing.
    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return;
        }

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    // Read an optional command-line value for the automated build workflow.
    private static string Arg(string name)
    {
        string[] arguments = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(arguments, name);

        if (index >= 0 && index + 1 < arguments.Length)
        {
            return arguments[index + 1];
        }

        return null;
    }
}
