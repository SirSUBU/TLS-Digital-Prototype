using System;
using Talos.Enemies;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class SurvivalConfigurationCheck
{
    [MenuItem("Talos/Enemies/Validate Survival Configuration")]
    public static void Validate()
    {
        EnemyWaveSchedule schedule = AssetDatabase.LoadAssetAtPath<EnemyWaveSchedule>("Assets/PlayerAbilities/Data/EnemyWaves.asset");
        Require(schedule != null && schedule.endlessSurvival, "Survival schedule is enabled");
        Require(schedule.GetPhase(0).enemies.Length == 2 && schedule.GetPhase(19.99f).enemies.Length == 2, "Opening pool has two types");
        Require(schedule.GetPhase(20).enemies.Length == 5 && schedule.GetPhase(30).startSeconds == 30, "Five types at 20s, escalation at 30s");
        Require(schedule.ReplacementCount(39.99f, 10) == 2 && schedule.ReplacementCount(39.99f, 11) == 1, "Early threshold is inclusive");
        Require(schedule.ReplacementCount(40, 20) == 2 && schedule.ReplacementCount(40, 21) == 1, "40s threshold is inclusive");
        Require(schedule.ReplacementCount(120, 20) == 3
            && schedule.ReplacementCount(180, 20) == 3
            && schedule.ReplacementCount(240, 21) == 1,
            "Replacement count stays fixed after two minutes");
        EnemyAgent boss = schedule.bossPrefab;
        Require(boss != null && boss.Kind == EnemyKind.BossHen && boss.startingHealth == 100, "Boss prefab and HP");
        EnemyAttackCycle cycle = boss.GetComponent<EnemyAttackCycle>();
        Require(cycle != null, "Boss attack cycle component");
        Require(boss.attackClip != null && cycle.closeRangeClip != null && boss.deathClip != null && boss.impactFrame == 16, "Boss attack clips and impact frame");
        Require(boss.attackClip.length >= 16f / boss.attackClip.frameRate && cycle.closeRangeClip.length >= 16f / cycle.closeRangeClip.frameRate, "Both attacks contain frame 16");
        AnimatorController controller = boss.GetComponent<Animator>().runtimeAnimatorController as AnimatorController;
        Require(controller != null && controller.layers.Length > 0, "Boss controller exists");
        foreach (string name in new[] { "Movement", "Attack", "AttackB", "Death" })
        {
            bool found = false;
            foreach (ChildAnimatorState child in controller.layers[0].stateMachine.states)
            {
                if (child.state.name == name && child.state.motion != null)
                {
                    found = true;
                }
            }

            Require(found, "Boss animator state: " + name);
        }

        Debug.Log("[Talos] Survival configuration checks passed. Test movement, damage, spawning and cleanup in Play Mode.");
    }

    private static void Require(bool condition, string description)
    {
        if (!condition)
        {
            throw new InvalidOperationException("Survival configuration: " + description);
        }
    }
}
