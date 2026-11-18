using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class EnemyAssetBuilder
{
    private const string ArtRoot =
        "Assets/Enemies/Art";

    private const string AnimationRoot =
        "Assets/Enemies/Animations";

    // Temporary scale until the team establishes
    // a consistent player and tile size.
    private const float PixelsPerUnit = 32f;

    [MenuItem("Talos/Enemies/Build Enemy Animations")]
    public static void BuildEnemyAnimations()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("Exit Play Mode before building.");
            return;
        }

        if (!Directory.Exists(ArtRoot))
        {
            Debug.LogError("Missing Assets/Enemies/Art. Pull the complete current main branch, including PNG and .meta files. See README.md; the playable Prototype scene is already included and does not require this builder.");
            return;
        }

        AssetDatabase.Refresh();

        // Fresh checkouts do not have generated animation directories yet.
        EnsureFolder(AnimationRoot + "/Melee");
        EnsureFolder(AnimationRoot + "/Ranged");

        ConfigureSprites();

        // Melee enemy animations.
        AnimationClip meleeMovement = CreateClip(
            "Melee/Walk",
            "Melee/Movement",
            "CommonMeleeB-Walk_",
            5, 10f, true
        );

        AnimationClip meleeAttack = CreateClip(
            "Melee/Attack",
            "Melee/Attack",
            "CommonMeleeB-Attack_",
            8, 12f, false
        );

        AnimationClip meleeDeath = CreateClip(
            "Melee/Death",
            "Melee/Death",
            "CommonMeleeB-Death_",
            12, 12f, false
        );

        // Ranged enemy animations.
        AnimationClip rangedMovement = CreateClip(
            "Ranged/Movement",
            "Ranged/Movement",
            "DronePodB-Move_",
            8, 10f, true
        );

        AnimationClip rangedAttack = CreateClip(
            "Ranged/Attack",
            "Ranged/Attack",
            "DronePodB-Attack_",
            16, 12f, false
        );

        AnimationClip rangedDeath = CreateClip(
            "Ranged/Death",
            "Ranged/Death",
            "DronePodB-Death_",
            14, 12f, false
        );

        // Create the two animation controllers.
        CreateController(
            "Melee/MeleeAnimator",
            meleeMovement,
            meleeAttack,
            meleeDeath
        );

        CreateController(
            "Ranged/RangedAnimator",
            rangedMovement,
            rangedAttack,
            rangedDeath
        );

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log(
            "[Talos] Enemy sprite and animation setup complete."
        );
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    private static void ConfigureSprites()
    {
        string[] files = Directory
            .GetFiles(
                ArtRoot,
                "*",
                SearchOption.AllDirectories
            )
            .Where(path =>
                path.EndsWith(
                    ".png",
                    StringComparison.OrdinalIgnoreCase
                ))
            .ToArray();

        int configured = 0;

        foreach (string file in files)
        {
            string path = file.Replace('\\', '/');

            TextureImporter importer =
                AssetImporter.GetAtPath(path)
                as TextureImporter;

            if (importer == null)
            {
                throw new Exception(
                    $"Unable to import texture: {path}"
                );
            }

            importer.textureType =
                TextureImporterType.Sprite;

            importer.spriteImportMode =
                SpriteImportMode.Single;

            importer.spritePixelsPerUnit =
                PixelsPerUnit;

            importer.filterMode = FilterMode.Point;

            importer.textureCompression =
                TextureImporterCompression.Uncompressed;

            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;

            TextureImporterSettings settings =
                new TextureImporterSettings();

            importer.ReadTextureSettings(settings);

            settings.spriteMeshType =
                SpriteMeshType.FullRect;

            settings.spriteAlignment =
                (int)SpriteAlignment.Center;

            importer.SetTextureSettings(settings);

            importer.SaveAndReimport();

            configured++;
        }

        Debug.Log(
            $"[Talos] Configured {configured} PNG sprites."
        );
    }

    private static AnimationClip CreateClip(
        string sourceFolder,
        string outputName,
        string framePrefix,
        int frameCount,
        float fps,
        bool loop)
    {
        string outputPath =
            $"{AnimationRoot}/{outputName}.anim";

        AnimationClip existing =
            AssetDatabase.LoadAssetAtPath<AnimationClip>(
                outputPath
            );

        if (existing != null)
        {
            return existing;
        }

        AnimationClip clip = new AnimationClip
        {
            frameRate = fps
        };

        ObjectReferenceKeyframe[] keys =
            new ObjectReferenceKeyframe[frameCount + 1];

        // Read frames in numerical order.
        for (int i = 0; i < frameCount; i++)
        {
            string spritePath =
                $"{ArtRoot}/{sourceFolder}/" +
                $"{framePrefix}{i + 1}.png";

            Sprite sprite =
                AssetDatabase.LoadAssetAtPath<Sprite>(
                    spritePath
                );

            if (sprite == null)
            {
                throw new Exception(
                    $"Sprite not found: {spritePath}"
                );
            }

            keys[i] = new ObjectReferenceKeyframe
            {
                time = i / fps,
                value = sprite
            };
        }

        // Allow the final sprite to display for
        // a complete frame interval.
        keys[frameCount] = new ObjectReferenceKeyframe
        {
            time = frameCount / fps,
            value = keys[frameCount - 1].value
        };

        EditorCurveBinding binding =
            EditorCurveBinding.PPtrCurve(
                "",
                typeof(SpriteRenderer),
                "m_Sprite"
            );

        AnimationUtility.SetObjectReferenceCurve(
            clip,
            binding,
            keys
        );

        var clipSettings =
            AnimationUtility.GetAnimationClipSettings(clip);

        clipSettings.loopTime = loop;

        AnimationUtility.SetAnimationClipSettings(
            clip,
            clipSettings
        );

        AssetDatabase.CreateAsset(clip, outputPath);

        Debug.Log(
            $"[Talos] Created {outputName}: " +
            $"{frameCount} frames at {fps} FPS."
        );

        return clip;
    }

    private static void CreateController(
        string outputName,
        AnimationClip movement,
        AnimationClip attack,
        AnimationClip death)
    {
        string path =
            $"{AnimationRoot}/{outputName}.controller";

        if (AssetDatabase.LoadAssetAtPath
            <AnimatorController>(path) != null)
        {
            return;
        }

        AnimatorController controller =
            AnimatorController
                .CreateAnimatorControllerAtPath(path);

        AnimatorStateMachine machine =
            controller.layers[0].stateMachine;

        AnimatorState movementState =
            machine.AddState(
                "Movement",
                new Vector3(280, 80, 0)
            );

        movementState.motion = movement;

        AnimatorState attackState =
            machine.AddState(
                "Attack",
                new Vector3(280, 160, 0)
            );

        attackState.motion = attack;

        AnimatorState deathState =
            machine.AddState(
                "Death",
                new Vector3(280, 240, 0)
            );

        deathState.motion = death;

        machine.defaultState = movementState;

        EditorUtility.SetDirty(controller);

        Debug.Log(
            $"[Talos] Created controller: {outputName}"
        );
    }
}
