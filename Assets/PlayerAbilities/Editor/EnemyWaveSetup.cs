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
            schedule.endlessSurvival = true;
            schedule.bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Enemies/Prefabs/BossHenEnemy.prefab").GetComponent<EnemyAgent>();
            schedule.groups = new[]
            {
                Group(config.melee, EnemyWaveSchedule.Formation.Cluster, 0.3f, 6, 7),
                Group(config.ranged, EnemyWaveSchedule.Formation.Cluster, 0.3f, 6, 7),
                Group(config.miniDrone, EnemyWaveSchedule.Formation.CrossingSwarm, 0.4f, 10, 15)
            };
            schedule.phases = new[]
            {
                Phase("Opening", 0f, 4, 21, 0.4f, Choice(config.melee, 50f), Choice(config.ranged, 50f)),
                Phase("Expanded pool", 20f, 4, 21, 0.4f, Choice(config.melee, 35f), Choice(config.ranged, 35f),
                    Choice(config.flamer, 10f), Choice(config.miniDrone, 12f), Choice(config.specialWalker, 8f)),
                Phase("Escalation", 30f, 4, 21, 0.3f, Choice(config.melee, 30f), Choice(config.ranged, 30f),
                    Choice(config.flamer, 14f), Choice(config.miniDrone, 16f), Choice(config.specialWalker, 10f))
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

    private static EnemyWaveSchedule.GroupRule Group(EnemyAgent prefab,
        EnemyWaveSchedule.Formation formation, float chance, int minimum, int maximum)
    {
        return new EnemyWaveSchedule.GroupRule
        {
            prefab = prefab,
            formation = formation,
            chance = chance,
            minimumCount = minimum,
            maximumCount = maximum
        };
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
