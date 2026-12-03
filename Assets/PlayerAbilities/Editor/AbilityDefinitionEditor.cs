using Talos.Abilities;
using UnityEditor;

// Show the fields used by this activation mode, so orbit assets do not ask for
// a flying projectile and normal shots do not show unused orbit settings.
[CustomEditor(typeof(AbilityDefinition))]
public class AbilityDefinitionEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        DrawField("abilityId");
        DrawField("displayName");
        DrawField("description");
        DrawField("icon");
        EditorGUILayout.Space();
        DrawField("activation");
        DrawField("damage");

        SerializedProperty activation = serializedObject.FindProperty("activation");
        AbilityActivation mode = (AbilityActivation)activation.enumValueIndex;

        if (mode == AbilityActivation.OrbitWhileEquipped)
        {
            DrawField("orbitPrefab");
            DrawField("orbitCount");
            DrawField("orbitRadius");
            DrawField("orbitSpeed");
            DrawField("orbitHitInterval");
        }
        else
        {
            DrawField("projectilePrefab");
            DrawField("projectileSpeed");
            DrawField("projectileLifetime");
            DrawField("cooldown");
            DrawField("projectileCount");
            DrawField("angleBetweenProjectiles");
            DrawField("enemiesPerProjectile");
        }

        if (mode == AbilityActivation.WithPrimaryFire)
        {
            EditorGUILayout.HelpBox("Fires with a successful primary shot, when this ability's cooldown is ready.", MessageType.Info);
        }

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawField(string name)
    {
        EditorGUILayout.PropertyField(serializedObject.FindProperty(name));
    }
}
