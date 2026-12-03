using System.IO;
using Talos.Abilities;
using Talos.Prototype;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Run once to create the saved HUD. After that, edit its Canvas/prefab normally.
public static class PlayerHUDSetup
{
    private const string Root = "Assets/PlayerAbilities/UI";
    private static TMP_FontAsset font;
    private static Sprite panel;
    private static Sprite normalFrame;
    private static Sprite selectedFrame;

    [MenuItem("Talos/Abilities/Create Missing Player HUD")]
    public static void CreateHUD()
    {
        Scene scene = SceneManager.GetActiveScene();

        if (EditorApplication.isPlaying || scene.isDirty || scene.path != AbilitySceneSetup.ScenePath)
        {
            throw new System.InvalidOperationException("Open the saved PlayerAbilities scene in Edit Mode first.");
        }

        if (Object.FindAnyObjectByType<PlayerHUD>() != null)
        {
            throw new System.InvalidOperationException("Player HUD already exists. Edit its saved objects directly.");
        }

        AssetDatabase.Refresh();
        ImportIcons();
        font = CreatePixelFont();
        panel = LoadSprite("Assets/Prototype/UI/DarkPanel.png");
        normalFrame = LoadSprite("Assets/Prototype/UI/Hud_Square_1.png");
        selectedFrame = LoadSprite("Assets/Prototype/UI/Hud_Square_2.png");

        PrototypeGame game = Object.FindAnyObjectByType<PrototypeGame>();
        PlayerAbilities abilities = game.Player.GetComponent<PlayerAbilities>();
        PlayerWallet wallet = game.Player.GetComponent<PlayerWallet>();

        GameObject root = new GameObject("Player HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = true;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        PlayerHUD hud = root.AddComponent<PlayerHUD>();

        // These groups use screen-edge anchors, so corners stay at the corners
        // when the Game view changes size.
        RectTransform health = Rect("Health", root.transform, new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(232f, 64f));
        Image("Panel", health, panel, new Vector2(116f, -32f), new Vector2(232f, 64f));
        hud.healthLabel = Label("Health Value", health, "HP 6 / 6", new Vector2(116f, -18f), new Vector2(210f, 24f), 20);
        Image("Empty Health Bar", health, LoadSprite("Assets/Prototype/UI/Hud_Lifebar A_1.png"), new Vector2(116f, -44f), new Vector2(208f, 24f));
        hud.healthFill = Image("Health Fill", health, LoadSprite("Assets/Prototype/UI/Hud_Lifebar A_2.png"), new Vector2(116f, -44f), new Vector2(208f, 24f));
        hud.healthFill.type = UnityEngine.UI.Image.Type.Filled;
        hud.healthFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;

        RectTransform timer = Rect("Round Timer", root.transform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(112f, 56f));
        Image("Panel", timer, panel, new Vector2(56f, -28f), new Vector2(112f, 56f));
        hud.timerLabel = Label("Time Remaining", timer, "02:00", new Vector2(56f, -28f), new Vector2(100f, 40f), 28);

        RectTransform stats = Rect("Scrap and Kills", root.transform, Vector2.one, new Vector2(-24f, -24f), new Vector2(224f, 80f));
        Image("Panel", stats, panel, new Vector2(112f, -40f), new Vector2(224f, 80f));
        Image("Scrap Icon", stats, LoadSprite(Root + "/Art/Scrap.png"), new Vector2(24f, -25f), new Vector2(28f, 28f));
        hud.scrapLabel = Label("Scrap Balance", stats, "SCRAP  0", new Vector2(129f, -25f), new Vector2(168f, 30f), 20);
        Image("Kills Icon", stats, LoadSprite(Root + "/Art/Kills.png"), new Vector2(24f, -57f), new Vector2(24f, 24f));
        hud.killsLabel = Label("Kill Count", stats, "KILLS  0", new Vector2(115f, -57f), new Vector2(140f, 24f), 16);
        hud.scrapGainLabel = Label("Recent Scrap Gain", stats, "", new Vector2(195f, -57f), new Vector2(48f, 24f), 16);
        hud.scrapGainLabel.color = new Color(1f, 0.8f, 0.3f);

        RectTransform actionBar = Rect("Action Bar", root.transform, new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(640f, 110f));
        float[] positions = { 40f, 126f, 224f, 310f, 408f, 494f, 580f };
        hud.primaryGun = CreateSlot("Rifle - 1", actionBar, positions[0], game.config.gun, "RIFLE", "1");
        hud.spreadGun = CreateSlot("Shotgun - 2", actionBar, positions[1], game.config.shotgun, "SHOTGUN", "2");
        hud.dashIcon = LoadSprite(Root + "/Art/Dash.png");
        hud.burstIcon = LoadSprite(Root + "/Art/Burst.png");
        hud.dash = CreateSlot("Dash - Shift", actionBar, positions[2], hud.dashIcon, "DASH", "SHIFT");
        hud.burst = CreateSlot("Burst - Right Mouse", actionBar, positions[3], hud.burstIcon, "BURST", "RMB");
        hud.abilitySlots = new HudActionSlot[abilities.SlotCount];

        for (int index = 0; index < abilities.SlotCount; index++)
        {
            AbilityDefinition ability = abilities.slots[index].startingAbility;
            string title = ability == null ? "OPEN SLOT" : ability.displayName.ToUpperInvariant();
            Sprite icon = ability == null ? null : ability.icon;
            hud.abilitySlots[index] = CreateSlot("Ability - " + abilities.slots[index].key, actionBar,
                408f + index * 86f, icon, title, abilities.slots[index].key.ToString());
        }

        RectTransform prompt = Rect("Round Prompt", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(420f, 88f));
        Image("Panel", prompt, panel, new Vector2(210f, -44f), new Vector2(420f, 88f));
        hud.roundPrompt = prompt.gameObject;
        hud.promptTitle = Label("Message", prompt, "PRESS ANY KEY TO START", new Vector2(210f, -30f), new Vector2(396f, 32f), 24);
        hud.promptDetail = Label("Hint", prompt, "WASD move   /   Mouse aim   /   Left click fire", new Vector2(210f, -62f), new Vector2(396f, 24f), 14);

        // Save the reusable prefab before adding scene-only references.
        PrefabUtility.SaveAsPrefabAssetAndConnect(root, Root + "/PlayerHUD.prefab", InteractionMode.AutomatedAction);
        hud.game = game;
        hud.abilities = abilities;
        hud.wallet = wallet;
        PrefabUtility.RecordPrefabInstancePropertyModifications(hud);

        // The old overlays remain in the original prototype scene. This scene
        // now has one Canvas instead of drawing both overlays on top of each other.
        PrototypeHUD oldHUD = Object.FindAnyObjectByType<PrototypeHUD>();
        AbilityHUD oldAbilities = Object.FindAnyObjectByType<AbilityHUD>();

        if (oldHUD != null)
        {
            Object.DestroyImmediate(oldHUD.gameObject);
        }

        if (oldAbilities != null)
        {
            Object.DestroyImmediate(oldAbilities.gameObject);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        AbilityDragSetup.Configure();
        Selection.activeGameObject = root;
    }

    private static HudActionSlot CreateSlot(string name, Transform parent, float x, Sprite artwork, string title, string key)
    {
        RectTransform slot = Rect(name, parent, new Vector2(0f, 1f), new Vector2(x, -4f), new Vector2(80f, 104f));
        slot.pivot = new Vector2(0.5f, 1f);
        HudActionSlot view = slot.gameObject.AddComponent<HudActionSlot>();
        view.normalFrame = normalFrame;
        view.selectedFrame = selectedFrame;
        view.frame = Image("Frame", slot, normalFrame, new Vector2(40f, -36f), new Vector2(72f, 72f));
        view.icon = Image("Icon", slot, artwork, new Vector2(40f, -28f), new Vector2(48f, 40f));
        view.icon.preserveAspect = true;
        view.icon.enabled = artwork != null;
        view.cooldownCover = Image("Cooldown Fill", slot, normalFrame, new Vector2(40f, -36f), new Vector2(72f, 72f));
        view.cooldownCover.color = new Color(0f, 0.04f, 0.08f, 0.9f);
        view.cooldownCover.type = UnityEngine.UI.Image.Type.Filled;
        view.cooldownCover.fillMethod = UnityEngine.UI.Image.FillMethod.Vertical;
        view.cooldownCover.fillAmount = 0f;
        view.cooldownLabel = Label("Seconds Remaining", slot, "", new Vector2(40f, -28f), new Vector2(64f, 30f), 24);
        view.keyLabel = Label("Key", slot, key, new Vector2(40f, -57f), new Vector2(64f, 24f), 16);
        view.nameLabel = Label("Name", slot, title, new Vector2(40f, -86f), new Vector2(84f, 34f), 14);
        view.nameLabel.textWrappingMode = TextWrappingModes.Normal;
        return view;
    }

    // Groups use their anchor as their pivot. Children are placed from the group's
    // top-left corner, so their pixel coordinates remain easy to edit.
    private static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static UnityEngine.UI.Image Image(string name, Transform parent, Sprite sprite, Vector2 position, Vector2 size)
    {
        RectTransform rect = Rect(name, parent, new Vector2(0f, 1f), position, size);
        rect.pivot = new Vector2(0.5f, 0.5f);
        UnityEngine.UI.Image image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    private static TMP_Text Label(string name, Transform parent, string text, Vector2 position, Vector2 size, int fontSize)
    {
        RectTransform rect = Rect(name, parent, new Vector2(0f, 1f), position, size);
        rect.pivot = new Vector2(0.5f, 0.5f);
        TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.fontSize = fontSize;
        label.text = text;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.raycastTarget = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        return label;
    }

    private static Sprite LoadSprite(string path)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static void ImportIcons()
    {
        foreach (string file in Directory.GetFiles(Root + "/Art", "*.png"))
        {
            string path = file.Replace('\\', '/');
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }
    }

    private static TMP_FontAsset CreatePixelFont()
    {
        string path = Root + "/PixelDroid SDF.asset";
        TMP_FontAsset saved = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);

        if (saved != null)
        {
            return saved;
        }

        Font source = AssetDatabase.LoadAssetAtPath<Font>("Assets/Prototype/UI/PixelDroid-Regular.otf");
        TMP_FontAsset result = TMP_FontAsset.CreateFontAsset(source);
        result.name = "PixelDroid SDF";
        result.TryAddCharacters("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 /:+.-");
        result.atlasPopulationMode = AtlasPopulationMode.Static;
        AssetDatabase.CreateAsset(result, path);
        AssetDatabase.AddObjectToAsset(result.material, result);

        foreach (Texture2D atlas in result.atlasTextures)
        {
            AssetDatabase.AddObjectToAsset(atlas, result);
        }

        AssetDatabase.SaveAssets();
        return result;
    }
}
