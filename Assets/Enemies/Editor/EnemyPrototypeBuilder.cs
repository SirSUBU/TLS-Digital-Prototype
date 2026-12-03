using System;
using System.IO;
using System.Linq;
using Talos.Enemies;
using Talos.Enemies.Testing;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Generates assets locally, using the user's existing licensed sprite PNGs and GUIDs.
// Does not change SampleScene, project settings, build profile, layers, or packages.
public static class EnemyPrototypeBuilder
{
    private const string Root = "Assets/Enemies";
    private const string Art = Root + "/Art";
    private const string Anim = Root + "/Animations";
    private const string Prefabs = Root + "/Prefabs";
    private const string Test = Root + "/Testing/Generated";
    private const string TestScene = Test + "/EnemyPrototype.unity";
    private const float ArenaWidth = 44f;
    private const float ArenaHeight = 36f;
    [MenuItem("Talos/Enemies/Build Enemy Prototype")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[Talos] Exit Play Mode before building.");
            return;
        }

        try
        {
            AssetDatabase.Refresh();
            ValidateArtwork();
            EnemyAssetBuilder.BuildEnemyAnimations();
            ValidateAnimations();
            bool exists = File.Exists(TestScene)
                || File.Exists(Prefabs + "/MeleeEnemy.prefab")
                || File.Exists(Prefabs + "/RangedEnemy.prefab")
                || File.Exists(Prefabs + "/EnemyLaser.prefab");
            string rebuildMessage = "This rewrites the generated enemy prefabs and test scene, "
                + "including their Inspector values. Your existing artwork, clips, controllers "
                + "and other scenes will not be modified.";
            if (exists && !Application.isBatchMode && !EditorUtility.DisplayDialog(
                "Rebuild enemy prototype?", rebuildMessage, "Rebuild", "Cancel"))
            {
                return;
            }

            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            EnsureFolder(Prefabs);
            EnsureFolder(Test);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Material material = GetUnlitMaterial();
            EnemyProjectile projectile = CreateProjectile(material);
            EnemyAgent melee = CreateEnemy(EnemyKind.Melee, projectile, material);
            EnemyAgent ranged = CreateEnemy(EnemyKind.Ranged, projectile, material);
            BuildTestScene(melee, ranged, material);
            if (!EditorSceneManager.SaveScene(scene, TestScene))
            {
                throw new Exception("Unable to save the test scene.");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Talos] Built melee, ranged and laser prefabs and EnemyPrototype test scene. Press Play; use WASD/arrows, K or click to defeat, R to reset.");
        }
        catch (Exception ex)
        {
            Debug.LogError("[Talos] Prototype build stopped: " + ex.Message + "\n" + ex.StackTrace);
        }
    }

    private static void ValidateArtwork()
    {
        // Check exact input names before generating anything. Missing PNGs are expected in the upload, not on the original Mac.
        CheckFrames("Melee/Walk", "CommonMeleeB-Walk_", 5);
        CheckFrames("Melee/Attack", "CommonMeleeB-Attack_", 8);
        CheckFrames("Melee/Death", "CommonMeleeB-Death_", 12);
        CheckFrames("Ranged/Movement", "DronePodB-Move_", 8);
        CheckFrames("Ranged/Attack", "DronePodB-Attack_", 16);
        CheckFrames("Ranged/Death", "DronePodB-Death_", 14);
        Need<Sprite>(Art + "/Projectiles/Hen Laser-Bullet.png");
    }

    private static void CheckFrames(string folder, string prefix, int count)
    {
        for (int i = 1; i <= count; i++)
        {
            Need<Sprite>($"{Art}/{folder}/{prefix}{i}.png");
        }
    }

    private static void ValidateAnimations()
    {
        foreach (string type in new[] { "Melee", "Ranged" })
        {
            var controller = Need<AnimatorController>($"{Anim}/{type}/{type}Animator.controller");
            foreach (string name in new[] { "Movement", "Attack", "Death" })
            {
                var clip = Need<AnimationClip>($"{Anim}/{type}/{name}.anim");
                var state = controller.layers[0].stateMachine.states.FirstOrDefault(s => s.state.name == name).state;
                if (state == null || state.motion != clip)
                {
                    throw new Exception($"Missing/mismatched state {type}/{name}. Run the existing Build Enemy Animations tool if assets are missing.");
                }

                var bindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);
                if (bindings.Length != 1
                    || bindings[0].path != ""
                    || bindings[0].type != typeof(SpriteRenderer)
                    || bindings[0].propertyName != "m_Sprite")
                {
                    throw new Exception($"Unexpected sprite binding in {type}/{name}.");
                }

                if (AnimationUtility.GetObjectReferenceCurve(clip, bindings[0]).Any(k => k.value == null))
                {
                    throw new Exception($"Missing sprite reference in {type}/{name}; restore the original artwork and .meta files first.");
                }
            }
        }
    }

    private static T Need<T>(string path)
        where T : UnityEngine.Object
    {
        T result = AssetDatabase.LoadAssetAtPath<T>(path);
        if (result == null)
        {
            throw new Exception($"Missing {typeof(T).Name}: {path}. Use the original Git-connected project with its PNGs, or restore the PNGs to the replica before opening it.");
        }

        return result;
    }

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

    private static Material GetUnlitMaterial()
    {
        string path = Test + "/EnemyPreviewUnlit.mat";
        Material result = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (result != null)
        {
            return result;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null)
        {
            shader = Shader.Find("Sprites/Default");
        }

        if (shader == null)
        {
            throw new Exception("Sprite unlit shader not found.");
        }

        result = new Material(shader);
        AssetDatabase.CreateAsset(result, path);
        return result;
    }

    private static EnemyProjectile CreateProjectile(Material material)
    {
        GameObject obj = new GameObject("EnemyLaser");
        var renderer = obj.AddComponent<SpriteRenderer>();
        renderer.sprite = Need<Sprite>(Art + "/Projectiles/Hen Laser-Bullet.png");
        renderer.sharedMaterial = material;
        renderer.sortingOrder = 15;
        // 50x6 at 32 PPU is ~1.56 units long; scale down provisionally for readability.
        obj.transform.localScale = Vector3.one * 0.5f;
        var shot = obj.AddComponent<EnemyProjectile>();
        shot.speed = 9f;
        shot.lifetime = 4f;
        shot.hitRadius = 0.09f;
        return SavePrefab<EnemyProjectile>(obj, Prefabs + "/EnemyLaser.prefab");
    }

    private static EnemyAgent CreateEnemy(EnemyKind kind, EnemyProjectile projectile, Material material)
    {
        bool melee = kind == EnemyKind.Melee;
        string type = melee ? "Melee" : "Ranged";
        var obj = new GameObject(type + "Enemy");
        var renderer = obj.AddComponent<SpriteRenderer>();
        renderer.sprite = Need<Sprite>(Art + (melee ? "/Melee/Walk/CommonMeleeB-Walk_1.png" : "/Ranged/Movement/DronePodB-Move_1.png"));
        renderer.sharedMaterial = material;
        renderer.sortingOrder = 5;
        var animator = obj.AddComponent<Animator>();
        animator.runtimeAnimatorController = Need<AnimatorController>($"{Anim}/{type}/{type}Animator.controller");
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var body = obj.AddComponent<Rigidbody2D>();
        body.gravityScale = 0f;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        var collider = obj.AddComponent<CircleCollider2D>();
        collider.radius = melee ? 0.40f : 0.55f; // provisional: actual opaque body not in ZIP
        var agent = obj.AddComponent<EnemyAgent>();
        agent.kind = kind;
        agent.attackStyle = melee ? EnemyAttackStyle.Contact : EnemyAttackStyle.Projectile;
        agent.moveSpeed = melee ? 3.5f : 2.75f;
        agent.pixelsPerUnit = renderer.sprite.pixelsPerUnit;
        agent.meleeGapPixels = 3f;
        agent.rangedTiles = 7f;
        agent.tileWorldSize = 1f;
        agent.attackClip = Need<AnimationClip>($"{Anim}/{type}/Attack.anim");
        agent.deathClip = Need<AnimationClip>($"{Anim}/{type}/Death.anim");
        agent.impactFrame = melee ? 4 : 7;
        agent.recoverySeconds = melee ? 0.25f : 0.35f;
        agent.projectilePrefab = melee ? null : projectile;
        agent.muzzleOffset = 0.65f;
        return SavePrefab<EnemyAgent>(obj, Prefabs + "/" + type + "Enemy.prefab");
    }

    private static T SavePrefab<T>(GameObject obj, string path)
        where T : Component
    {
        GameObject asset;
        try
        {
            asset = PrefabUtility.SaveAsPrefabAsset(obj, path);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(obj);
        }

        if (asset == null)
        {
            throw new Exception("Prefab save failed: " + path);
        }

        return asset.GetComponent<T>();
    }

    private static Sprite MakeTestSprite(string name, Func<int, int, Color32> pixel)
    {
        // Original geometric placeholder art, not sourced from the paid asset pack.
        string path = Test + "/" + name + ".png";
        var texture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        try
        {
            var colors = new Color32[32 * 32];
            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    colors[y * 32 + x] = pixel(x, y);
                }
            }

            texture.SetPixels32(colors);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(texture);
        }

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 32f;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
        return Need<Sprite>(path);
    }

    private static void BuildTestScene(EnemyAgent melee, EnemyAgent ranged, Material material)
    {
        Sprite tile = MakeTestSprite("TestGridTile", (x, y) => (x == 0 || y == 0) ? new Color32(52, 67, 79, 255) : new Color32(33, 43, 54, 255));
        Sprite playerSprite = MakeTestSprite("TestTarget", (x, y) =>
        {
            float dx = x - 15.5f, dy = y - 15.5f;
            float d = dx * dx + dy * dy;
            if (d > 15f * 15f)
            {
                return new Color32(0, 0, 0, 0);
            }

            if (d > 12f * 12f)
            {
                return new Color32(195, 233, 255, 255);
            }

            return new Color32(62, 144, 221, 255);
        });
        var areaObj = new GameObject("Temporary Arena (test only)");
        var area = areaObj.AddComponent<EnemySpawnArea>();
        area.size = new Vector2(ArenaWidth, ArenaHeight);
        var floor = areaObj.AddComponent<SpriteRenderer>();
        floor.sprite = tile;
        floor.sharedMaterial = material;
        floor.drawMode = SpriteDrawMode.Tiled;
        floor.size = area.size;
        floor.sortingOrder = -20;
        MakeWall(areaObj.transform, "North", new Vector2(0, ArenaHeight / 2 + .5f), new Vector2(ArenaWidth + 2, 1));
        MakeWall(areaObj.transform, "South", new Vector2(0, -ArenaHeight / 2 - .5f), new Vector2(ArenaWidth + 2, 1));
        MakeWall(areaObj.transform, "East", new Vector2(ArenaWidth / 2 + .5f, 0), new Vector2(1, ArenaHeight));
        MakeWall(areaObj.transform, "West", new Vector2(-ArenaWidth / 2 - .5f, 0), new Vector2(1, ArenaHeight));
        var player = new GameObject("Temporary Player Target (test only)");
        var sr = player.AddComponent<SpriteRenderer>();
        sr.sprite = playerSprite;
        sr.sharedMaterial = material;
        sr.sortingOrder = 10;
        var rb = player.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.mass = 5f;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        player.AddComponent<CircleCollider2D>().radius = .43f;
        var target = player.AddComponent<EnemyTarget>();
        var cameraObject = new GameObject("Enemy Test Camera");
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(0, 0, -10f);
        var camera = cameraObject.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 9f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.055f, .075f, .095f);
        cameraObject.AddComponent<AudioListener>();
        cameraObject.AddComponent<EnemyPrototypeCamera>().target = player.transform;
        var spawner = new GameObject("Enemy Spawner").AddComponent<EnemySpawner>();
        spawner.meleePrefab = melee;
        spawner.rangedPrefab = ranged;
        spawner.target = target;
        spawner.playerCamera = camera;
        spawner.spawnArea = area;
        var tester = player.AddComponent<EnemyPrototypePlayer>();
        tester.testCamera = camera;
        tester.spawner = spawner;
        Selection.activeGameObject = spawner.gameObject;
    }

    private static void MakeWall(Transform parent, string name, Vector2 position, Vector2 size)
    {
        var wall = new GameObject("Test wall " + name);
        wall.transform.SetParent(parent, false);
        wall.transform.localPosition = position;
        wall.AddComponent<BoxCollider2D>().size = size;
    }
}
