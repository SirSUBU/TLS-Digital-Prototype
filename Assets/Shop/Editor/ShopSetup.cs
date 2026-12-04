using System.Collections.Generic;
using Talos.Abilities;
using Talos.Progression;
using Talos.Prototype;
using Talos.Shop;
using Talos.Weapons;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UIImage = UnityEngine.UI.Image;

// Run once to create the shop catalog, card prefab and shop Canvas in the
// PlayerAbilities scene. After that, edit the saved objects directly.
public static class ShopSetup
{
    private const string Root = "Assets/Shop";
    private const string CatalogPath = Root + "/Data/ShopCatalog.asset";
    private const string ShopPrefabPath = Root + "/UI/Shop.prefab";
    private const string CardPrefabPath = Root + "/UI/ShopOfferCard.prefab";

    // Pixel-art 9-slice borders: left, bottom, right, top (in source pixels).
    private static readonly Dictionary<string, Vector4> Borders = new Dictionary<string, Vector4>
    {
        { "ShopFrame", new Vector4(8, 8, 8, 8) },
        { "ShopTitle", new Vector4(6, 6, 6, 6) },
        { "ShopCard", new Vector4(4, 4, 4, 10) },
        { "ShopCardSelected", new Vector4(4, 4, 4, 10) },
        { "ShopIconTile", new Vector4(4, 4, 4, 7) },
        { "ShopButton", new Vector4(4, 6, 4, 6) },
        { "ShopBattleButton", new Vector4(4, 6, 4, 8) },
        { "ShopTag", new Vector4(3, 3, 3, 3) },
        { "ShopGrid", Vector4.zero },
        { "ShopPill", Vector4.zero }
    };

    private static readonly Color Dark = new Color(0.04f, 0.05f, 0.07f);
    private static readonly Color Blue = new Color(0.12f, 0.36f, 0.85f);
    private static readonly Color Grey = new Color(0.23f, 0.25f, 0.28f);
    private static readonly Color Orange = new Color(0.88f, 0.33f, 0.12f);

    private static TMP_FontAsset font;

    [MenuItem("Talos/Shop/Create Missing Shop")]
    public static void CreateShop()
    {
        Scene scene = SceneManager.GetActiveScene();

        if (EditorApplication.isPlaying || scene.isDirty || scene.path != AbilitySceneSetup.ScenePath)
        {
            throw new System.InvalidOperationException("Open the saved PlayerAbilities scene in Edit Mode first.");
        }

        if (Object.FindAnyObjectByType<ShopController>() != null)
        {
            throw new System.InvalidOperationException("The shop already exists. Edit its saved objects directly.");
        }

        PrototypeGame game = Object.FindAnyObjectByType<PrototypeGame>();

        if (game == null || game.Player == null)
        {
            throw new System.InvalidOperationException("Game Manager with a Player was not found in this scene.");
        }

        System.IO.Directory.CreateDirectory(Root + "/Data");
        AssetDatabase.Refresh();
        ImportArt();
        font = CreateFont();
        ShopCatalog catalog = CreateCatalog();
        ShopOfferCard cardPrefab = CreateCardPrefab();

        GameObject root = new GameObject("Shop", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = true;
        canvas.sortingOrder = 20;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;

        ShopController shop = root.AddComponent<ShopController>();
        shop.catalog = catalog;
        ShopWindow view = root.AddComponent<ShopWindow>();
        view.shop = shop;
        view.cardPrefab = cardPrefab;

        // HUD button below the scrap panel (top-right corner).
        RectTransform open = Anchored("Open Shop Button", root.transform, Vector2.one, new Vector2(-24f, -112f), new Vector2(224f, 44f));
        view.openButton = ButtonImage(open, "ShopButton", Blue, out _);
        view.openButtonLabel = Label("Label", open, "SHOP / B", 0f, 0f, 224f, 44f, 20, TextAlignmentOptions.Center);

        // Full-screen window: dim backdrop plus a centred portrait panel.
        RectTransform window = Stretch("Window", root.transform);
        view.window = window.gameObject;
        UIImage backdrop = window.gameObject.AddComponent<UIImage>();
        backdrop.color = new Color(0f, 0f, 0f, 0.72f);

        RectTransform panel = Anchored("Panel", window, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 650f));

        // Title plate with the little decorative pills from the reference.
        RectTransform title = Box("Title", panel, 60f, 0f, 440f, 64f);
        Sliced(title, "ShopTitle", Color.white);
        Label("Text", title, "Shop", 0f, 4f, 440f, 52f, 34, TextAlignmentOptions.Center);

        for (int dot = 0; dot < 3; dot++)
        {
            Simple(Box("Dot " + (dot + 1), title, 18f + dot * 10f, 50f, 7f, 5f), "ShopPill", new Color(0.6f, 0.63f, 0.68f));
        }

        Simple(Box("Orange Pill", title, 388f, 49f, 16f, 7f), "ShopPill", new Color(0.93f, 0.6f, 0.2f));
        Simple(Box("Blue Pill", title, 408f, 49f, 16f, 7f), "ShopPill", new Color(0.2f, 0.5f, 0.95f));
        Simple(Box("Connector", panel, 220f, 64f, 120f, 10f), null, new Color(0.75f, 0.78f, 0.82f));

        // Body: bright frame over a tiled grid.
        RectTransform body = Box("Body", panel, 0f, 74f, 560f, 410f);
        Sliced(body, "ShopFrame", Color.white);
        UIImage grid = Image("Grid", body, "ShopGrid", 4f, 4f, 552f, 402f, Color.white);
        grid.type = UIImage.Type.Tiled;
        grid.pixelsPerUnitMultiplier = 0.5f;

        string[] tabNames = { "Weapons", "Upgrades", "Boosts" };
        view.tabButtons = new Button[tabNames.Length];
        view.tabImages = new UIImage[tabNames.Length];

        for (int index = 0; index < tabNames.Length; index++)
        {
            RectTransform tab = Box(tabNames[index] + " Tab", body, 16f + index * 180f, 14f, 168f, 40f);
            view.tabButtons[index] = ButtonImage(tab, "ShopButton", index == 0 ? Blue : Grey, out view.tabImages[index]);
            Label("Label", tab, tabNames[index], 0f, 0f, 168f, 40f, 20, TextAlignmentOptions.Center);
        }

        Simple(Box("Divider", body, 8f, 62f, 544f, 2f), null, new Color(0.95f, 0.96f, 0.97f));
        view.listContent = CreateList(body, out view.scroll);

        // Footer: scrap balance and the blue buy button, like Inventory / Refresh.
        RectTransform balance = Box("Scrap Balance", panel, 0f, 494f, 272f, 64f);
        Sliced(balance, "ShopButton", new Color(0.17f, 0.19f, 0.22f));
        Image("Scrap Icon", balance, AssetDatabase.LoadAssetAtPath<Sprite>("Assets/PlayerAbilities/UI/Art/Scrap.png"),
            20f, 18f, 28f, 28f, Color.white);
        Label("Caption", balance, "Scrap", 60f, 8f, 196f, 20f, 14, TextAlignmentOptions.Left).color = new Color(0.7f, 0.74f, 0.8f);
        view.balanceLabel = Label("Amount", balance, "0", 60f, 26f, 196f, 32f, 26, TextAlignmentOptions.Left);
        view.balanceLabel.color = new Color(1f, 0.8f, 0.3f);

        RectTransform buy = Box("Buy Button", panel, 288f, 494f, 272f, 64f);
        view.buyButton = ButtonImage(buy, "ShopButton", Blue, out view.buyImage);
        view.buyTitle = Label("Title", buy, "Buy", 0f, 8f, 272f, 28f, 24, TextAlignmentOptions.Center);
        view.buyDetail = Label("Detail", buy, "Cost: 0", 0f, 36f, 272f, 20f, 14, TextAlignmentOptions.Center);
        view.buyDetail.color = new Color(0.8f, 0.85f, 0.92f);

        view.feedbackLabel = Label("Feedback", panel, "", 0f, 562f, 560f, 22f, 16, TextAlignmentOptions.Center);

        RectTransform resume = Box("Resume Battle Button", panel, 150f, 590f, 260f, 56f);
        view.resumeButton = ButtonImage(resume, "ShopBattleButton", Orange, out UIImage resumeImage);
        resumeImage.type = UIImage.Type.Tiled;
        Label("Label", resume, "Resume Battle", 0f, 4f, 260f, 52f, 24, TextAlignmentOptions.Center);

        // Save the reusable prefab before adding scene-only references.
        PrefabUtility.SaveAsPrefabAssetAndConnect(root, ShopPrefabPath, InteractionMode.AutomatedAction);
        shop.game = game;
        shop.wallet = game.Player.GetComponent<PlayerWallet>();
        shop.abilities = game.Player.GetComponent<PlayerAbilities>();
        shop.weapons = game.Player.GetComponent<PlayerWeapons>();
        shop.stats = game.Player.GetComponent<PlayerStats>();
        PrefabUtility.RecordPrefabInstancePropertyModifications(shop);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Selection.activeObject = catalog;
        Debug.Log("Shop created. Edit prices in " + CatalogPath + " and press Play, then B to open it.");
    }

    private static ShopCatalog CreateCatalog()
    {
        ShopCatalog catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath);

        if (catalog != null)
        {
            return catalog;
        }

        catalog = ScriptableObject.CreateInstance<ShopCatalog>();
        catalog.entries = new[]
        {
            Gun("Rifle", 100),
            Gun("Shotgun", 100),
            Gun("Shuriken", 120),
            Gun("Kunai", 140),
            Ability("PlasmaBolt", 150, ShopRarity.Common),
            Ability("EchoShot", 200, ShopRarity.Common),
            Ability("OrbitGuard", 300, ShopRarity.Rare),
            Ability("HeavyMissile", 400, ShopRarity.Legendary),
            Upgrade("Vitality", 80, 40, ShopRarity.Common),
            Upgrade("RapidFire", 100, 50, ShopRarity.Common),
            Upgrade("QuickTrigger", 100, 50, ShopRarity.Common),
            Upgrade("Armor", 120, 60, ShopRarity.Rare),
            Upgrade("Recovery", 150, 75, ShopRarity.Rare),
            Upgrade("Overdrive", 60, 0, ShopRarity.Common),
            Upgrade("Guard", 60, 0, ShopRarity.Rare)
        };
        AssetDatabase.CreateAsset(catalog, CatalogPath);
        return catalog;
    }

    private static ShopEntry Gun(string name, int price)
    {
        string path = "Assets/PlayerWeapons/Data/" + name + "/" + name + ".asset";
        return new ShopEntry
        {
            weapon = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(path),
            price = price,
            priceIncreasePerRank = 0
        };
    }

    private static ShopEntry Ability(string name, int price, ShopRarity rarity)
    {
        return new ShopEntry
        {
            ability = AssetDatabase.LoadAssetAtPath<AbilityDefinition>("Assets/PlayerAbilities/Data/" + name + ".asset"),
            price = price,
            priceIncreasePerRank = 0,
            rarity = rarity
        };
    }

    private static ShopEntry Upgrade(string name, int price, int increase, ShopRarity rarity)
    {
        return new ShopEntry
        {
            upgrade = AssetDatabase.LoadAssetAtPath<StatUpgrade>("Assets/PlayerProgression/Data/Upgrades/" + name + ".asset"),
            price = price,
            priceIncreasePerRank = increase,
            rarity = rarity
        };
    }

    // One list card: rarity icon tile, tag pill, name with underline,
    // highlighted description and the price on the right.
    private static ShopOfferCard CreateCardPrefab()
    {
        ShopOfferCard saved = AssetDatabase.LoadAssetAtPath<ShopOfferCard>(CardPrefabPath);

        if (saved != null)
        {
            return saved;
        }

        GameObject root = new GameObject("Shop Offer Card", typeof(RectTransform));
        RectTransform rect = (RectTransform)root.transform;
        rect.sizeDelta = new Vector2(528f, 104f);
        root.AddComponent<LayoutElement>().preferredHeight = 104f;
        ShopOfferCard card = root.AddComponent<ShopOfferCard>();

        card.normalBackground = LoadSprite("ShopCard");
        card.selectedBackground = LoadSprite("ShopCardSelected");
        card.button = ButtonImage(rect, "ShopCard", Color.white, out card.background);
        card.button.transition = Selectable.Transition.ColorTint;

        card.iconTile = Image("Icon Tile", rect, "ShopIconTile", 12f, 12f, 80f, 80f, Color.white);
        card.icon = Image("Icon", rect, (Sprite)null, 20f, 20f, 64f, 64f, Color.white);
        card.icon.preserveAspect = true;

        RectTransform badge = Box("Rank Badge", rect, 8f, 72f, 26f, 24f);
        Sliced(badge, "ShopTag", Dark);
        card.rankBadge = badge.gameObject;
        card.rankLabel = Label("Rank", badge, "1", 0f, 0f, 26f, 24f, 16, TextAlignmentOptions.Center);

        RectTransform tag = Box("Tag", rect, 106f, 8f, 104f, 20f);
        Sliced(tag, "ShopTag", new Color(0.35f, 0.38f, 0.42f));
        card.tagPill = tag.gameObject;
        card.tagLabel = Label("Label", tag, "UNIQUE", 0f, 0f, 104f, 20f, 12, TextAlignmentOptions.Center);

        card.nameLabel = Label("Name", rect, "Item", 106f, 30f, 300f, 26f, 22, TextAlignmentOptions.Left);
        card.underline = Image("Underline", rect, (Sprite)null, 106f, 57f, 300f, 2f, Color.white);
        card.descriptionLabel = Label("Description", rect, "", 106f, 62f, 304f, 40f, 13, TextAlignmentOptions.TopLeft);
        card.descriptionLabel.textWrappingMode = TextWrappingModes.Normal;
        card.descriptionLabel.overflowMode = TextOverflowModes.Ellipsis;

        card.scrapIcon = Image("Scrap Icon", rect, AssetDatabase.LoadAssetAtPath<Sprite>("Assets/PlayerAbilities/UI/Art/Scrap.png"),
            420f, 40f, 22f, 22f, Color.white);
        card.priceLabel = Label("Price", rect, "0", 448f, 36f, 72f, 30f, 22, TextAlignmentOptions.Left);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, CardPrefabPath);
        Object.DestroyImmediate(root);
        return prefab.GetComponent<ShopOfferCard>();
    }

    private static RectTransform CreateList(RectTransform body, out ScrollRect scroll)
    {
        RectTransform view = Box("Offer List", body, 12f, 72f, 536f, 330f);
        scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 24f;

        RectTransform viewport = Stretch("Viewport", view);
        viewport.gameObject.AddComponent<RectMask2D>();
        UIImage hit = viewport.gameObject.AddComponent<UIImage>();
        hit.color = Color.clear;

        RectTransform content = new GameObject("Offers", typeof(RectTransform)).GetComponent<RectTransform>();
        content.SetParent(viewport, false);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = Vector2.zero;
        VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 8f;
        layout.padding = new RectOffset(4, 4, 4, 4);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = viewport;
        scroll.content = content;
        return content;
    }

    // Children use top-left pixel coordinates inside their parent, so values
    // match what you see when measuring the layout.
    private static RectTransform Box(string name, Transform parent, float x, float y, float width, float height)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    private static RectTransform Anchored(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static RectTransform Stretch(string name, Transform parent)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static UIImage Sliced(RectTransform rect, string sprite, Color color)
    {
        UIImage image = rect.gameObject.AddComponent<UIImage>();
        image.sprite = LoadSprite(sprite);
        image.type = UIImage.Type.Sliced;
        image.pixelsPerUnitMultiplier = 0.5f;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static UIImage Simple(RectTransform rect, string sprite, Color color)
    {
        UIImage image = rect.gameObject.AddComponent<UIImage>();
        image.sprite = sprite == null ? null : LoadSprite(sprite);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static UIImage Image(string name, Transform parent, string sprite, float x, float y, float width, float height, Color color)
    {
        UIImage image = Image(name, parent, LoadSprite(sprite), x, y, width, height, color);
        image.type = UIImage.Type.Sliced;
        image.pixelsPerUnitMultiplier = 0.5f;
        return image;
    }

    private static UIImage Image(string name, Transform parent, Sprite sprite, float x, float y, float width, float height, Color color)
    {
        UIImage image = Box(name, parent, x, y, width, height).gameObject.AddComponent<UIImage>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static Button ButtonImage(RectTransform rect, string sprite, Color color, out UIImage image)
    {
        image = Sliced(rect, sprite, color);
        image.raycastTarget = true;
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        Navigation none = new Navigation { mode = Navigation.Mode.None };
        button.navigation = none;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1f, 1f, 1f, 1f);
        colors.normalColor = new Color(0.88f, 0.88f, 0.88f, 1f);
        colors.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
        colors.selectedColor = colors.normalColor;
        colors.disabledColor = new Color(0.75f, 0.75f, 0.75f, 1f);
        button.colors = colors;
        return button;
    }

    private static TMP_Text Label(string name, Transform parent, string text, float x, float y, float width, float height,
        int size, TextAlignmentOptions alignment)
    {
        TextMeshProUGUI label = Box(name, parent, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.fontSize = size;
        label.text = text;
        label.alignment = alignment;
        label.color = Color.white;
        label.raycastTarget = false;
        label.richText = true;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        return label;
    }

    private static Sprite LoadSprite(string name)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/" + name + ".png");
    }

    private static void ImportArt()
    {
        foreach (KeyValuePair<string, Vector4> art in Borders)
        {
            string path = Root + "/Art/" + art.Key + ".png";
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.spriteBorder = art.Value;

            // Tiled images need a full-rectangle mesh.
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }
    }

    // The HUD font only contains a few characters; the shop needs punctuation
    // such as % and commas, so it gets its own copy with all printable ASCII.
    private static TMP_FontAsset CreateFont()
    {
        string path = Root + "/UI/PixelDroid Shop SDF.asset";
        TMP_FontAsset saved = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);

        if (saved != null)
        {
            return saved;
        }

        Font source = AssetDatabase.LoadAssetAtPath<Font>("Assets/Prototype/UI/PixelDroid-Regular.otf");
        TMP_FontAsset result = TMP_FontAsset.CreateFontAsset(source);
        result.name = "PixelDroid Shop SDF";
        string ascii = "";

        for (char c = ' '; c <= '~'; c++)
        {
            ascii += c;
        }

        result.TryAddCharacters(ascii);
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
