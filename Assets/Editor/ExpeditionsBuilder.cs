using UnityEditor;
using UnityEngine;

// FINPALS > Build Expeditions: imports the expedition part-2 art (expedition_art.py - postcards, the
// Explorer's Map, the deep-event badges + finds, souvenir art + icons, the album/map buttons) and
// builds the SOUVENIR decorations (Resources/CareItems/Souvenir_<id>.prefab; see Souvenirs).
public static class ExpeditionsBuilder
{
    const float GRID = 32f, FLOOR_Y = -4.06f;
    const string SV = "Assets/Resources/Souvenirs/", UI = "Assets/Resources/UI/", OUT = "Assets/Resources/CareItems/";

    // id, name, description, mote colour, rarity
    static readonly (string id, string name, string desc, Color mote, FishRarity rarity)[] ITEMS =
    {
        ("bottle", "Message Bottle", "Brought home from the Kelp Forest. The note inside still says HELLO!", new Color(0.55f, 0.9f, 1f), FishRarity.Uncommon),
        ("glow_coral", "Glow Coral", "A twig of glowing coral from the Twilight Reef. Its tips light up at night.", new Color(0.45f, 1f, 0.82f), FishRarity.Normal),
        ("crystal", "Abyss Crystal", "Grown in the dark for a thousand years. It hums softly in the tank.", new Color(0.55f, 0.92f, 1f), FishRarity.Rare),
        ("ship_bell", "Ship's Bell", "From the Sunken Wreck, mossy and still ringing. DING!", new Color(0.6f, 0.95f, 0.65f), FishRarity.Uncommon),
        ("fallen_star", "Fallen Star", "It fell all the way to the bottom of the sea, and now it naps in your tank.", new Color(1f, 0.85f, 0.45f), FishRarity.Special),
        ("angler", "Angler Lamp", "A lost anglerfish light from the Abyss, still glowing for whoever finds it.", new Color(0.5f, 1f, 0.86f), FishRarity.Uncommon),
        ("glowshrooms", "Glowshroom Patch", "Glowing mushrooms from the Glowshroom Grotto - a gift from the Mushroom Keepers.", new Color(0.55f, 0.75f, 1f), FishRarity.UltraRare),
        ("spirit_lantern", "Spirit Lantern", "A little spirit lives inside. It lights the way home from Spirit Pond.", new Color(0.75f, 0.82f, 1f), FishRarity.UltraRare),
        ("crystal_falls", "Crystal Falls", "A tiny glowing waterfall from Crystal Falls. It never runs dry.", new Color(0.45f, 0.88f, 1f), FishRarity.UltraRare),
    };

    [MenuItem("FINPALS/Build Expeditions")]
    public static string Build()
    {
        AssetDatabase.Refresh();
        var template = (TextureImporter)AssetImporter.GetAtPath("Assets/Resources/Care/shrimp_walk_0.png");
        int n = 0;
        foreach (var dir in new[] { "Assets/Resources/Dive", "Assets/Resources/Souvenirs", "Assets/Resources/Satchel" })
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir })) { Import(template, AssetDatabase.GUIDToAssetPath(guid)); n++; }
        Import(template, UI + "postcard.png"); Import(template, UI + "chart.png");
        foreach (var it in ITEMS) Import(template, UI + "souvenir_" + it.id + ".png");

        var rt = AssetDatabase.LoadAssetAtPath<GameObject>(OUT + "Toy_hoop.prefab").GetComponentInChildren<SpriteRenderer>();
        var glowMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Decor/GlowSprite.mat");
        string missing = "";
        foreach (var it in ITEMS)
        {
            var art = Load(SV + it.id + ".png");
            var halo = Load(SV + it.id + "_glow.png");
            if (art == null) { missing += " " + it.id; continue; }
            float w = art.rect.width / 4f, h = art.rect.height / 4f;                  // art px (1x grid)

            var root = new GameObject("Souvenir_" + it.id);
            var glow = Part(root, "Glow", rt, -1, halo);
            glow.sharedMaterial = glowMat;
            glow.color = new Color(1, 1, 1, 0.4f);
            Part(root, "Body", rt, 0, art);

            var d = root.AddComponent<Decoration>();
            d.id = Souvenirs.PREFIX + it.id; d.displayName = it.name; d.description = it.desc;
            d.icon = Load(UI + "souvenir_" + it.id + ".png"); d.shopArt = art;
            d.shellCost = 0; d.pearlCost = 0; d.souvenir = true;
            d.rarity = it.rarity; d.mythic = it.rarity == FishRarity.Special;
            d.startRow = Decoration.Row.Middle;
            d.halfWidth = w / GRID * .5f; d.halfHeight = h / GRID * .5f;
            d.floorY = FLOOR_Y; d.groundY = FLOOR_Y + h / GRID * .5f - 2f / GRID;
            d.minStep = 0; d.maxStep = 0; d.startStep = 0;

            var g = root.AddComponent<SouvenirGlow>();
            g.glow = glow; g.mote = it.mote; g.moteAt = new Vector2(0f, h / GRID * 0.15f);

            PrefabUtility.SaveAsPrefabAsset(root, OUT + "Souvenir_" + it.id + ".prefab");
            Object.DestroyImmediate(root);
        }
        AssetDatabase.SaveAssets();
        return "imported " + n + " textures, built " + ITEMS.Length + " souvenirs" + (missing.Length > 0 ? "  MISSING:" + missing : "");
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
        imp.maxTextureSize = 2048;
        imp.SaveAndReimport();
    }
}
