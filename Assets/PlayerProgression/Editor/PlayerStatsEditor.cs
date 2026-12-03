using Talos.Progression;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(PlayerStats))]
public class PlayerStatsEditor : Editor
{
    private int previewSlot;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.HelpBox("Base Stats holds the baseline. Support slots hold permanent run upgrades. "
            + "Temporary power-ups use a duration and do not take a support slot.", MessageType.Info);

        if (!Application.isPlaying)
        {
            return;
        }

        PlayerStats stats = (PlayerStats)target;
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Current stats", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Max HP", stats.MaximumHealth.ToString());
        EditorGUILayout.LabelField("Fire rate", stats.FireRate.ToString("0.00") + "x");
        EditorGUILayout.LabelField("Proc rate", stats.ProcRate.ToString("0.00") + "x");
        EditorGUILayout.LabelField("Damage reduction", stats.DamageReduction.ToString("P0"));
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Preview only - no scrap spent", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Pause to equip support items. Retry clears upgrades and buffs.", MessageType.None);
        previewSlot = EditorGUILayout.IntSlider("Support slot", previewSlot, 0, Mathf.Max(0, stats.SlotCount - 1));

        if (stats.catalog == null)
        {
            return;
        }

        foreach (StatUpgrade upgrade in stats.catalog)
        {
            if (upgrade == null)
            {
                continue;
            }

            if (upgrade.durationSeconds > 0f)
            {
                if (GUILayout.Button("Preview " + upgrade.displayName))
                {
                    stats.TryApplyPowerUp(upgrade);
                }

                float remaining = stats.PowerUpRemaining(upgrade);

                if (remaining > 0f)
                {
                    EditorGUILayout.LabelField("Time left", remaining.ToString("0.0") + "s");
                }
            }
            else
            {
                using (new EditorGUI.DisabledScope(!stats.CanEditSupport || !stats.CanUpgrade(upgrade)))
                {
                    if (GUILayout.Button("Upgrade + equip " + upgrade.displayName))
                    {
                        stats.TryUpgrade(upgrade);
                        stats.TryEquip(previewSlot, upgrade);
                    }
                }
            }
        }
    }
}
