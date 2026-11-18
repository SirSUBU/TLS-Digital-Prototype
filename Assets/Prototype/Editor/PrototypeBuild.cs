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
    private const string Root="Assets/Prototype";
    public const string ScenePath=Root+"/Scenes/Prototype.unity";

    [MenuItem("Talos/Prototype/Rebuild Playable Prototype")]
    public static void Generate()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode first.");
        if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        if(!Application.isBatchMode && File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Rebuild generated prototype?","This replaces Prototype.unity and its generated configuration. Normal play does not require rebuilding.","Rebuild","Cancel"))return;
        AssetDatabase.Refresh();
        ImportArtwork();
        // Keep Uzziel's committed artwork, animation GUIDs and tuned prefabs.
        // Generation is only a fallback for an intentionally incomplete setup.
        if (!File.Exists("Assets/Enemies/Prefabs/MeleeEnemy.prefab") ||
            !File.Exists("Assets/Enemies/Prefabs/RangedEnemy.prefab"))
            EnemyPrototypeBuilder.Build();
        EnsureFolder(Root+"/Scenes");EnsureFolder(Root+"/Data");
        string configPath=Root+"/Data/PrototypeConfig.asset";
        var config=AssetDatabase.LoadAssetAtPath<PrototypeConfig>(configPath);
        if(config==null){config=ScriptableObject.CreateInstance<PrototypeConfig>();AssetDatabase.CreateAsset(config,configPath);}
        config.idle=Frames("Idle");config.run=Frames("Run");config.dash=Frames("Dash");config.death=Frames("Death");
        config.gun=Need<Sprite>(Root+"/Art/Weapons/MachineGun_1.png");
        config.gunFlash=Need<Sprite>(Root+"/Art/Weapons/MachineGun_2.png");
        config.shotgun=Need<Sprite>(Root+"/Art/Weapons/Shotgun_01.png");
        config.shotgunFlash=Need<Sprite>(Root+"/Art/Weapons/Shotgun_02.png");
        config.bullet=Need<Sprite>(Root+"/Art/Weapons/Bullet-MachineGun.png");
        config.melee=Need<GameObject>("Assets/Enemies/Prefabs/MeleeEnemy.prefab").GetComponent<EnemyAgent>();
        config.ranged=Need<GameObject>("Assets/Enemies/Prefabs/RangedEnemy.prefab").GetComponent<EnemyAgent>();
        config.ranged.projectilePrefab.blockingLayers=1<<8;
        EditorUtility.SetDirty(config.ranged.projectilePrefab);
        config.spriteMaterial=Need<Material>("Assets/Enemies/Testing/Generated/EnemyPreviewUnlit.mat");
        config.panel=Need<Texture2D>(Root+"/UI/DarkPanel.png");
        config.healthFrame=Need<Texture2D>(Root+"/UI/Hud_Lifebar A_1.png");
        config.healthFill=Need<Texture2D>(Root+"/UI/Hud_Lifebar A_2.png");
        config.slot=Need<Texture2D>(Root+"/UI/Hud_Square_1.png");
        config.selectedSlot=Need<Texture2D>(Root+"/UI/Hud_Square_2.png");
        config.font=Need<Font>(Root+"/UI/PixelDroid-Regular.otf");config.roundSeconds=120;
        EditorUtility.SetDirty(config);
        Scene scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var obj=new GameObject("Talos Prototype");obj.AddComponent<PrototypeGame>().config=config;
        if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new Exception("Could not save prototype scene.");
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
        PlayerSettings.productName="Talos - The Last Stand";
        PlayerSettings.companyName="Cheese Studio";
        PlayerSettings.defaultScreenWidth=1280;PlayerSettings.defaultScreenHeight=720;
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        AssetDatabase.SaveAssets();AssetDatabase.Refresh();
        VerifyAssets();
        Debug.Log("[Talos] Portable prototype generated: "+ScenePath);
    }

    public static void GenerateAndBuild(){Generate();BuildWindows();}

    public static void BuildWindows()
    {
        VerifyAssets();
        string output=Arg("-prototypeBuild") ?? "Builds/Windows/Talos.exe";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{ScenePath},locationPathName=output,target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
        if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Build failed: "+report.summary.result);
        Debug.Log("[Talos] Build succeeded: "+output);
    }

    public static void VerifyAssets()
    {
        var config=Need<PrototypeConfig>(Root+"/Data/PrototypeConfig.asset");
        if(config.idle.Length<1 || config.run.Length<2 || config.dash.Length<2 || config.death.Length<2)throw new Exception("Player frames missing.");
        foreach(var array in new[]{config.idle,config.run,config.dash,config.death})
            if(array.Any(x=>x==null))throw new Exception("Player animation has null frames.");
        if(config.melee==null || config.ranged==null || config.bullet==null || config.font==null)throw new Exception("Core references missing.");
        foreach (var enemy in new[] { config.melee, config.ranged })
        {
            if (enemy.GetComponent<SpriteRenderer>().sprite == null)
                throw new Exception("Enemy sprite missing: " + enemy.name);
            var controller = enemy.GetComponent<Animator>().runtimeAnimatorController;
            if (controller == null) throw new Exception("Enemy animator missing: " + enemy.name);
            foreach (var clip in controller.animationClips)
                foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                    if (AnimationUtility.GetObjectReferenceCurve(clip, binding).Any(frame => frame.value == null))
                        throw new Exception("Missing animation artwork: " + clip.name);
        }
        foreach(string path in AssetDatabase.GetDependencies(ScenePath,true))
        {
            if(!path.StartsWith("Assets/"))continue;
            if(!File.Exists(path))throw new Exception("Missing scene dependency: "+path);
            if(!File.Exists(path+".meta"))throw new Exception("Missing metadata: "+path);
        }
        EditorSceneManager.OpenScene(ScenePath);
        foreach(var obj in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
            if(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(obj)>0)throw new Exception("Missing script on "+obj.name);
        Debug.Log("[Talos] Asset and scene dependency validation passed.");
    }

    private static void ImportArtwork()
    {
        foreach(string path in Directory.GetFiles(Root,"*.png",SearchOption.AllDirectories))
        {
            string normalized=path.Replace('\\','/');
            var importer=(TextureImporter)AssetImporter.GetAtPath(normalized);
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
            importer.spritePixelsPerUnit=32;importer.filterMode=FilterMode.Point;
            importer.textureCompression=TextureImporterCompression.Uncompressed;importer.mipmapEnabled=false;
            importer.alphaIsTransparency=true;importer.npotScale=TextureImporterNPOTScale.None;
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
    private static Sprite[] Frames(string name)=>Directory.GetFiles(Root+"/Art/Player/"+name,"*.png")
        .OrderBy(x=>int.Parse(Regex.Match(Path.GetFileNameWithoutExtension(x),@"(\d+)$").Value))
        .Select(x=>Need<Sprite>(x.Replace('\\','/'))).ToArray();
    private static T Need<T>(string path)where T:UnityEngine.Object=>AssetDatabase.LoadAssetAtPath<T>(path)??throw new Exception("Missing project asset: "+path);
    private static void EnsureFolder(string path){if(AssetDatabase.IsValidFolder(path))return;string parent=Path.GetDirectoryName(path).Replace('\\','/');EnsureFolder(parent);AssetDatabase.CreateFolder(parent,Path.GetFileName(path));}
    private static string Arg(string name){string[] a=Environment.GetCommandLineArgs();int i=Array.IndexOf(a,name);return i>=0 && i+1<a.Length?a[i+1]:null;}
}
