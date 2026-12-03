using Talos.Abilities;
using UnityEditor;
using UnityEngine;

// The normal Inspector remains available. These buttons let a teammate try a
// purchased ability while the shop is still being built; they are Editor-only.
[CustomEditor(typeof(PlayerAbilities))]
public sealed class PlayerAbilitiesEditor : Editor
{
    private int previewSlot;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(
            "Catalog lists available abilities. Starting Unlocked sets ownership. " +
            "Slots set the keys and starting equipment. An empty slot is intentional.", MessageType.Info);

        if (!Application.isPlaying)
        {
            return;
        }

        PlayerAbilities abilities = (PlayerAbilities)target;

        if (abilities.catalog == null || abilities.SlotCount == 0)
        {
            return;
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Preview a purchase (Editor only)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("These buttons do not spend money or save purchases. Retry resets the loadout.", MessageType.None);

        string[] labels = new string[abilities.SlotCount];

        for (int index = 0; index < labels.Length; index++)
        {
            labels[index] = "Slot " + (index + 1);

            if (abilities.slots[index] != null)
            {
                labels[index] += " (" + abilities.slots[index].key + ")";
            }
        }

        previewSlot = EditorGUILayout.Popup("Equip into", Mathf.Clamp(previewSlot, 0, labels.Length - 1), labels);

        foreach (AbilityDefinition ability in abilities.catalog)
        {
            if (ability == null || !ability.IsReady())
            {
                continue;
            }

            if (GUILayout.Button("Unlock + equip " + ability.displayName))
            {
                bool previousPermission = abilities.EquipmentChangesAllowed;
                abilities.SetEquipmentChangesAllowed(true);
                abilities.Unlock(ability);

                if (!abilities.TryEquip(previewSlot, ability))
                {
                    Debug.Log("Could not equip: this ability may already be in another slot.", abilities);
                }

                abilities.SetEquipmentChangesAllowed(previousPermission);
            }
        }
    }
}
