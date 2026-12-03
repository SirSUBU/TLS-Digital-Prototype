using System.IO;
using Talos.Abilities;
using Talos.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Creates the separate ability scene once. Normal editing happens directly in
// the saved scene/prefabs, not by rebuilding them on every Play.
public static class AbilitySceneSetup
{
    public const string ScenePath = "Assets/PlayerAbilities/Scenes/PlayerAbilities.unity";
    private const string PrefabPath = "Assets/PlayerAbilities/Prefabs/PlayerWithAbilities.prefab";

    [MenuItem("Talos/Abilities/Open Ability Scene")]
    public static void OpenScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Leave Play Mode before opening the ability scene.");
            return;
        }

        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            EditorSceneManager.OpenScene(ScenePath);
        }
    }

    [MenuItem("Talos/Abilities/Create Missing Ability Scene")]
    public static void CreateScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new System.InvalidOperationException("Leave Play Mode before creating the scene.");
        }

        if (File.Exists(ScenePath) || File.Exists(PrefabPath))
        {
            throw new System.InvalidOperationException("Ability scene/prefab already exists. Open and edit it directly.");
        }

        // Do not replace unsaved user work. The caller can save it first.
        for (int index = 0; index < SceneManager.sceneCount; index++)
        {
            if (SceneManager.GetSceneAt(index).isDirty)
            {
                throw new System.InvalidOperationException("Save your open scenes before creating the ability scene.");
            }
        }

        Directory.CreateDirectory("Assets/PlayerAbilities/Scenes");
        AssetDatabase.Refresh();
        AssetDatabase.CopyAsset("Assets/Prototype/Scenes/Prototype.unity", ScenePath);
        Scene scene = EditorSceneManager.OpenScene(ScenePath);
        PrototypeGame game = Object.FindFirstObjectByType<PrototypeGame>();
        GameObject playerObject = game.Player.gameObject;

        AbilityDefinition plasma = LoadAbility("PlasmaBolt");
        AbilityDefinition scatter = LoadAbility("ScatterPulse");
        AbilityDefinition missile = LoadAbility("HeavyMissile");

        GameObject muzzle = new GameObject("Ability Muzzle");
        muzzle.transform.SetParent(playerObject.transform, false);

        PlayerAbilities abilities = playerObject.AddComponent<PlayerAbilities>();
        abilities.muzzle = muzzle.transform;
        abilities.catalog = new[] { plasma, scatter, missile };
        abilities.startingUnlocked = new[] { plasma, missile };
        abilities.slots = new[]
        {
            new PlayerAbilities.AbilitySlot
            {
                label = "Plasma",
                key = Key.Q,
                startingAbility = plasma
            },
            new PlayerAbilities.AbilitySlot
            {
                label = "Missile",
                key = Key.E,
                startingAbility = missile
            },
            new PlayerAbilities.AbilitySlot
            {
                label = "Future ability",
                key = Key.F,
                startingAbility = null
            }
        };

        // Saving a connected prefab instance creates a VARIANT. It inherits the
        // original player's movement, weapon and physics setup.
        PrefabUtility.SaveAsPrefabAssetAndConnect(playerObject, PrefabPath, InteractionMode.AutomatedAction);
        abilities.game = game;
        PrefabUtility.RecordPrefabInstancePropertyModifications(abilities);
        playerObject.name = "Player - Guns and Abilities";

        GameObject hudObject = new GameObject("Ability HUD - Q E F");
        AbilityHUD hud = hudObject.AddComponent<AbilityHUD>();
        hud.playerAbilities = abilities;
        hud.slotFrame = game.config.slot;
        hud.font = game.config.font;

        // A blank definition is a safe starting point for a teammate's next item.
        // It is intentionally absent from the playable catalog until configured.
        string templatePath = "Assets/PlayerAbilities/Data/NewAbilityTemplate.asset";

        if (AssetDatabase.LoadAssetAtPath<AbilityDefinition>(templatePath) == null)
        {
            AbilityDefinition template = ScriptableObject.CreateInstance<AbilityDefinition>();
            template.displayName = "New ability - configure before using";
            AssetDatabase.CreateAsset(template, templatePath);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = playerObject;

        if (SceneView.lastActiveSceneView != null)
        {
            SceneView.lastActiveSceneView.in2DMode = true;
            SceneView.lastActiveSceneView.Frame(new Bounds(playerObject.transform.position, new Vector3(10f, 7f, 1f)), false);
        }

        Debug.Log("Saved the ability scene and PlayerWithAbilities prefab variant.");
    }

    private static AbilityDefinition LoadAbility(string name)
    {
        return AssetDatabase.LoadAssetAtPath<AbilityDefinition>("Assets/PlayerAbilities/Data/" + name + ".asset");
    }
}
