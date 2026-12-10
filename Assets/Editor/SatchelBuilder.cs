using UnityEditor;
using UnityEngine;

// FINPALS > Build Satchel: imports the EXPLORER'S SATCHEL art (satchel_art.py) and builds the
// TREASURE CHEST decoration (Resources/CareItems/SatchelChest.prefab - a free gift everyone gets).
// The finds themselves need no prefabs: Satchel.FINDS + Resources/Satchel/<id>.png.
public static class SatchelBuilder
{
    const float GRID = 32f, FLOOR_Y = -4.06f;
    const int W = 34, H = 30;
    const string DIR = "Assets/Resources/Satchel/", UI = "Assets/Resources/UI/", OUT = "Assets/Resources/CareItems/";

    [MenuItem("FINPALS/Build Satchel")]
    public static string Build()
    {
        AssetDatabase.Refresh();
        var template = (TextureImporter)AssetImporter.GetAtPath("Assets/Resources/Care/shrimp_walk_0.png");
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Satchel" }))
            Import(template, AssetDatabase.GUIDToAssetPath(guid));
        Import(template, UI + "satchel.png");
        Import(template, UI + "satchel_chest.png");

        var rt = AssetDatabase.LoadAssetAtPath<GameObject>(OUT + "Toy_hoop.prefab").GetComponentInChildren<SpriteRenderer>();
        var glowMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Decor/GlowSprite.mat");

        var root = new GameObject("SatchelChest");
        var body = Part(root, "Body", rt, 0, Load(DIR + "chest_shut.png"));
        var glow = Part(root, "Glow", rt, -1, Load(DIR + "chest_glow.png"));
        glow.sharedMaterial = glowMat;
        glow.color = new Color(1, 1, 1, 0);

        var d = root.AddComponent<Decoration>();
        d.id = "treasure_chest"; d.displayName = "Treasure Chest";
        d.description = "Your EXPLORER'S SATCHEL in the tank. It fills up with treasure as your fish find things on expeditions - tap it to look inside.";
        d.icon = Load(UI + "satchel_chest.png"); d.shopArt = d.icon;
        d.shellCost = 0; d.pearlCost = 0; d.soldByOlive = true; d.freeGift = true;
        d.rarity = FishRarity.Normal; d.startRow = Decoration.Row.Middle;
        d.halfWidth = W / GRID * .5f; d.halfHeight = H / GRID * .5f;
        d.floorY = FLOOR_Y; d.groundY = FLOOR_Y + H / GRID * .5f - 2f / GRID;
        d.minStep = 0; d.maxStep = 0; d.startStep = 0;

        var c = root.AddComponent<TreasureChest>();
        c.body = body; c.glow = glow;
        c.shut = Load(DIR + "chest_shut.png"); c.mid = Load(DIR + "chest_mid.png");
        c.open = new[] { Load(DIR + "chest_open_0.png"), Load(DIR + "chest_open_1.png"), Load(DIR + "chest_open_2.png") };
        c.sparks = new[] { Load("Assets/Resources/OliveItems/spark_0.png"), Load("Assets/Resources/OliveItems/spark_1.png") };

        bool missing = c.shut == null || c.mid == null || System.Array.Exists(c.open, x => x == null) || glow.sprite == null || d.icon == null;
        string path = OUT + "SatchelChest.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        int finds = 0;
        foreach (var f in Satchel.FINDS) if (Load(DIR + f.id + ".png") != null) finds++;
        return path + (missing ? "  MISSING ART" : "") + "  finds with art: " + finds + "/" + Satchel.FINDS.Length;
    }

    static SpriteRenderer Part(GameObject root, string name, SpriteRenderer template, int order, Sprite sprite)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sharedMaterial = template.sharedMaterial;
        r.sortingLayerID = template.sortingLayerID;
        r.sortingOrder = order;
        r.sprite = sprite;
        return r;
    }

    static Sprite Load(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

    static void Import(TextureImporter template, string path)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null || template == null) return;
        var st = new TextureImporterSettings();
        template.ReadTextureSettings(st);
        st.spriteAlignment = (int)SpriteAlignment.Center;
        st.spritePivot = new Vector2(0.5f, 0.5f);
        st.spritePixelsPerUnit = 128;
        st.spriteMode = (int)SpriteImportMode.Single;
        imp.SetTextureSettings(st);
        imp.textureType = TextureImporterType.Sprite;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.filterMode = FilterMode.Point;
        imp.mipmapEnabled = false;
        imp.SaveAndReimport();
    }
}
