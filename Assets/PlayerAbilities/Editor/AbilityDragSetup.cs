using Talos.Abilities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Sets up saved UI objects once. The normal Canvas Inspector handles later edits.
public static class AbilityDragSetup
{
    private const string HudPath = "Assets/PlayerAbilities/UI/PlayerHUD.prefab";
    private const string SlotPath = "Assets/PlayerAbilities/UI/AbilitySlot.prefab";

    [MenuItem("Talos/Abilities/Set Up Ability Dragging")]
    public static void Configure()
    {
        Scene scene = SceneManager.GetActiveScene();

        if (EditorApplication.isPlaying || scene.isDirty || scene.path != AbilitySceneSetup.ScenePath)
        {
            throw new System.InvalidOperationException("Open the saved PlayerAbilities scene in Edit Mode first.");
        }

        GameObject root = PrefabUtility.LoadPrefabContents(HudPath);

        try
        {
            PlayerHUD hud = root.GetComponent<PlayerHUD>();
            AddIfMissing<GraphicRaycaster>(root);
            RectTransform actionBar = (RectTransform)root.transform.Find("Action Bar");
            ConfigureLayout(actionBar.gameObject, 20f);
            ContentSizeFitter fitter = AddIfMissing<ContentSizeFitter>(actionBar.gameObject);
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            actionBar.pivot = new Vector2(0.5f, 0f);

            RectTransform weapons = Group(actionBar, "Weapons");
            RectTransform movement = Group(actionBar, "Dash and Burst");
            RectTransform abilities = Group(actionBar, "Abilities");
            MoveCard(hud.primaryGun, weapons);
            MoveCard(hud.spreadGun, weapons);
            MoveCard(hud.dash, movement);
            MoveCard(hud.burst, movement);

            for (int index = 0; index < hud.abilitySlots.Length; index++)
            {
                HudActionSlot card = hud.abilitySlots[index];
                MoveCard(card, abilities);
                card.frame.raycastTarget = true;
                AbilitySlotDrag drag = AddIfMissing<AbilitySlotDrag>(card.gameObject);
                drag.hud = hud;
                drag.slotIndex = index;
            }

            // A separate card prefab lets the HUD support more configured slots.
            // It has no scene references until PlayerHUD connects it.
            if (AssetDatabase.LoadAssetAtPath<GameObject>(SlotPath) == null)
            {
                GameObject template = Object.Instantiate(hud.primaryGun.gameObject);
                template.name = "Ability Slot";
                AddIfMissing<AbilitySlotDrag>(template).hud = null;
                HudActionSlot card = template.GetComponent<HudActionSlot>();
                card.frame.raycastTarget = true;
                card.ShowAction(null, "OPEN SLOT", "", 0f, 1f, false);
                PrefabUtility.SaveAsPrefabAsset(template, SlotPath);
                Object.DestroyImmediate(template);
            }

            hud.abilityBar = abilities;
            hud.abilitySlotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SlotPath).GetComponent<HudActionSlot>();
            PrefabUtility.SaveAsPrefabAsset(root, HudPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        // The project uses Unity's Input System, including for mouse drag events.
        if (Object.FindAnyObjectByType<EventSystem>() == null)
        {
            GameObject events = new GameObject("UI Event System", typeof(EventSystem));
            events.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        SyncSceneSlots();
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Talos/Abilities/Sync HUD Slots")]
    public static void SyncSceneSlots()
    {
        if (EditorApplication.isPlaying)
        {
            return;
        }

        PlayerHUD hud = Object.FindAnyObjectByType<PlayerHUD>();

        if (hud == null)
        {
            return;
        }

        hud.SyncAbilitySlots();
        PrefabUtility.RecordPrefabInstancePropertyModifications(hud);

        foreach (HudActionSlot card in hud.abilitySlots)
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(card.gameObject);
            PrefabUtility.RecordPrefabInstancePropertyModifications(card.GetComponent<AbilitySlotDrag>());
            PrefabUtility.RecordPrefabInstancePropertyModifications(card.frame);
            PrefabUtility.RecordPrefabInstancePropertyModifications(card.icon);
            PrefabUtility.RecordPrefabInstancePropertyModifications(card.nameLabel);
            PrefabUtility.RecordPrefabInstancePropertyModifications(card.keyLabel);
        }

        EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
        EditorSceneManager.SaveScene(hud.gameObject.scene);
    }

    private static RectTransform Group(Transform parent, string name)
    {
        Transform existing = parent.Find(name);
        RectTransform group;

        if (existing == null)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform));
            group = obj.GetComponent<RectTransform>();
            group.SetParent(parent, false);
        }
        else
        {
            group = (RectTransform)existing;
        }

        ConfigureLayout(group.gameObject, 8f);
        return group;
    }

    private static void ConfigureLayout(GameObject obj, float spacing)
    {
        HorizontalLayoutGroup layout = AddIfMissing<HorizontalLayoutGroup>(obj);
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.LowerCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
    }

    private static void MoveCard(HudActionSlot card, Transform parent)
    {
        card.transform.SetParent(parent, false);
        LayoutElement size = AddIfMissing<LayoutElement>(card.gameObject);
        size.preferredWidth = 80f;
        size.preferredHeight = 110f;
    }

    private static T AddIfMissing<T>(GameObject obj) where T : Component
    {
        T component = obj.GetComponent<T>();
        return component != null ? component : obj.AddComponent<T>();
    }
}
