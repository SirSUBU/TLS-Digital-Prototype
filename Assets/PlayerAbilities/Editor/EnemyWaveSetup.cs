using Talos.Enemies;
using Talos.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class EnemyWaveSetup
{
    [MenuItem("Talos/Enemies/Create Missing Wave Schedule")]
    public static void CreateSchedule()
    {
        Scene scene = SceneManager.GetActiveScene();

        if (EditorApplication.isPlaying || scene.isDirty || scene.path != AbilitySceneSetup.ScenePath)
        {
            throw new System.InvalidOperationException("Open the saved PlayerAbilities scene in Edit Mode first.");
        }

        PrototypeGame game = Object.FindAnyObjectByType<PrototypeGame>();
        string path = "Assets/PlayerAbilities/Data/EnemyWaves.asset";
        EnemyWaveSchedule schedule = AssetDatabase.LoadAssetAtPath<EnemyWaveSchedule>(path);

        if (schedule == null)
        {
            PrototypeConfig config = game.config;
            schedule = ScriptableObject.CreateInstance<EnemyWaveSchedule>();
            schedule.phases = new[]
            {
                Phase("Opening", 0f, 4, 6, 0.8f, Choice(config.melee, 1f)),
                Phase("Ranged enemies", 25f, 7, 9, 0.65f,
                    Choice(config.melee, 65f), Choice(config.ranged, 35f)),
                Phase("Drone pressure", 50f, 10, 12, 0.5f,
                    Choice(config.melee, 45f), Choice(config.ranged, 30f), Choice(config.miniDrone, 25f)),
                Phase("Flame enemies", 80f, 12, 15, 0.4f,
                    Choice(config.melee, 35f), Choice(config.ranged, 25f), Choice(config.miniDrone, 25f), Choice(config.flamer, 15f)),
                Phase("Last stand", 105f, 15, 18, 0.3f,
                    Choice(config.melee, 25f), Choice(config.ranged, 20f), Choice(config.miniDrone, 25f),
                    Choice(config.flamer, 20f), Choice(config.specialWalker, 10f))
            };
            AssetDatabase.CreateAsset(schedule, path);
        }

        game.Spawner.waveSchedule = schedule;
        EditorUtility.SetDirty(game.Spawner);
        PrefabUtility.RecordPrefabInstancePropertyModifications(game.Spawner);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
    }

    private static EnemyWaveSchedule.SpawnChoice Choice(EnemyAgent prefab, float weight)
    {
        return new EnemyWaveSchedule.SpawnChoice { prefab = prefab, weight = weight };
    }

    private static EnemyWaveSchedule.Phase Phase(string name, float start, int target, int limit,
        float interval, params EnemyWaveSchedule.SpawnChoice[] enemies)
    {
        return new EnemyWaveSchedule.Phase
        {
            name = name,
            startSeconds = start,
            targetAlive = target,
            maxAlive = limit,
            spawnInterval = interval,
            enemies = enemies
        };
    }
}
