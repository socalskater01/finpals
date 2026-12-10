using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Builds OLIVE's new wares (Resources/CareItems/*.prefab) from the art made by eels_art.py and
// olive_items_art.py:  FINPALS > Build Olive Items.
//   GARDEN  : bubble coral, lantern shell, glow mushrooms, sea anemone, crystal kelp, moonflower (LivingProp)
//   FRIENDS : garden eels (GardenEels), sea bunny + axolotl (SandCritter)
//   TIDAL   : mermaid, whirlpool, storm pearl clam (LivingProp, glows + sparkles)
// Prices / rarities / descriptions are in the tables below - edit and re-run, or tweak the prefabs.
public static class OliveItemsBuilder
{
    const float GRID = 32f, FLOOR_Y = -4.06f;
    const string ITEMS = "Assets/Resources/OliveItems/", CARE = "Assets/Resources/Care/", UI = "Assets/Resources/UI/", OUT = "Assets/Resources/CareItems/";
    const string GLOW_MAT = "Assets/Art/Decor/GlowSprite.mat";

    class Prop
    {
        public string id, name, desc; public int w, h, frames, shells, pearls;
        public FishRarity rarity = FishRarity.Normal; public bool mythic;
        public LivingProp.Style style = LivingProp.Style.Loop; public float fps = 4f;
        public bool glow; public float glowMin = .4f, glowMax = .85f, glowSpeed = 1.5f;
        public float bubbleEvery; public Vector2 bubbleFrom; public float bubbleSpread = .15f;
        public float sparkEvery; public Color spark = Color.white; public Rect sparkArea = new Rect(-.3f, 0, .6f, .5f); public float sparkRise = .25f, sparkLife = 1.2f;
        public Decoration.Row row = Decoration.Row.Middle;
    }

    static readonly Prop[] PROPS =
    {
        new Prop { id = "bubble_coral", name = "Bubble Coral", w = 28, h = 22, frames = 3, fps = 2f, style = LivingProp.Style.PingPong, shells = 140,
            desc = "A rock covered in round pink polyps that puff up in turn - and puff out bubbles.",
            bubbleEvery = 2.2f, bubbleFrom = new Vector2(0, .18f), bubbleSpread = .25f },
        new Prop { id = "lantern_shell", name = "Lantern Shell", w = 22, h = 16, frames = 4, fps = 6f, shells = 160,
            desc = "A conch with a little warm light flickering inside. Cosy on a dark night.",
            glow = true, glowMin = .5f, glowMax = .95f, glowSpeed = 5f },
        new Prop { id = "glow_mushrooms", name = "Glow Mushrooms", w = 28, h = 22, frames = 2, fps = 1.2f, shells = 350, rarity = FishRarity.Rare,
            desc = "RARE. Three sea mushrooms with glowing spots that blink on and off and give off tiny motes of light.",
            glow = true, glowMin = .3f, glowMax = .8f, glowSpeed = 1.6f, sparkEvery = .7f, spark = new Color(.55f, 1f, .85f, .9f),
            sparkArea = new Rect(-.35f, .05f, .7f, .2f), sparkRise = .18f },
        new Prop { id = "sea_anemone", name = "Sea Anemone", w = 28, h = 26, frames = 4, fps = 4f, shells = 380, rarity = FishRarity.Rare,
            desc = "RARE. A soft anemone whose pink-tipped tentacles sway with the current." },
        new Prop { id = "crystal_kelp", name = "Crystal Kelp", w = 22, h = 48, frames = 6, fps = 5f, shells = 700, pearls = 5, rarity = FishRarity.UltraRare,
            desc = "ULTRA RARE. Kelp grown out of crystal - see-through blades with glints of light climbing up them.",
            glow = true, glowMin = .25f, glowMax = .6f, glowSpeed = 1f, sparkEvery = .9f, spark = new Color(.7f, .9f, 1f, .9f),
            sparkArea = new Rect(-.25f, -.5f, .5f, 1.1f), sparkRise = .12f },
        new Prop { id = "moonflower", name = "Moonflower", w = 26, h = 38, frames = 8, fps = .8f, shells = 1500, pearls = 12, rarity = FishRarity.UltraRare, mythic = true,
            desc = "MYTHIC. A pale flower that slowly opens, glowing like the moon, and lets drift a little golden pollen.",
            glow = true, glowMin = .25f, glowMax = .85f, glowSpeed = .8f, sparkEvery = .6f, spark = new Color(1f, .9f, .55f, .9f),
            sparkArea = new Rect(-.2f, .15f, .4f, .2f), sparkRise = .2f, sparkLife = 1.6f },
        new Prop { id = "mermaid", name = "Mermaid Marina", w = 38, h = 44, frames = 10, fps = 6f, style = LivingProp.Style.Mermaid, shells = 9000, pearls = 60,
            rarity = FishRarity.Tidal, row = Decoration.Row.Front,
            desc = "TIDAL. Marina sits on her glowing coral rock - light runs down her scales, sparkles drift round her, and she waves at every fish that swims by.",
            glow = true, glowMin = .35f, glowMax = .8f, glowSpeed = 1.2f, sparkEvery = .3f, spark = new Color(1f, .75f, .95f, 1f),
            sparkArea = new Rect(-.55f, -.3f, 1.1f, .9f), sparkRise = .22f, sparkLife = 1.4f, bubbleEvery = 2.2f, bubbleFrom = new Vector2(-.12f, .3f) },
        new Prop { id = "whirlpool", name = "Tidal Whirlpool", w = 60, h = 46, frames = 8, fps = 10f, style = LivingProp.Style.Whirlpool, shells = 9000, pearls = 60,
            rarity = FishRarity.Tidal, row = Decoration.Row.Front,
            desc = "TIDAL. A swirling whirlpool in the sand with a twisting water spout - sparkles get pulled in round its glowing eye and shoot up the spout.",
            glow = true, glowMin = .45f, glowMax = .95f, glowSpeed = 2f, sparkEvery = .1f, spark = new Color(.6f, 1f, 1f, 1f),
            sparkArea = new Rect(-.75f, -.47f - .05f, 1.5f, .1f), sparkRise = .26f, sparkLife = 1.3f, bubbleEvery = .45f, bubbleFrom = new Vector2(0, -.4f), bubbleSpread = .08f },
        new Prop { id = "storm_clam", name = "Storm Pearl Clam", w = 48, h = 38, frames = 7, style = LivingProp.Style.Clam, shells = 9000, pearls = 60,
            rarity = FishRarity.Tidal, row = Decoration.Row.Front,
            desc = "TIDAL. A giant clam guarding a storm pearl. Every so often it creaks open and lightning crackles round the pearl. Tap it to peek inside.",
            glow = true, glowMin = .35f, glowMax = .8f, glowSpeed = 3f, sparkEvery = .07f, spark = new Color(.6f, .85f, 1f, 1f),
            sparkArea = new Rect(-.2f, -.12f, .4f, .2f), sparkRise = .3f, sparkLife = .6f },
    };

    [MenuItem("FINPALS/Build Olive Items")]
    public static string Build()
    {
        AssetDatabase.Refresh();
        var log = new System.Text.StringBuilder();
        var template = (TextureImporter)AssetImporter.GetAtPath(CARE + "shrimp_walk_0.png");
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/OliveItems" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid), f = System.IO.Path.GetFileName(p);
            bool critter = f.StartsWith("sea_bunny") || f.StartsWith("axolotl");
            Import(template, p, critter ? SpriteAlignment.BottomCenter : SpriteAlignment.Center);
        }
        foreach (var guid in AssetDatabase.FindAssets("eel_ t:Texture2D", new[] { "Assets/Resources/Care" }))
            Import(template, AssetDatabase.GUIDToAssetPath(guid), SpriteAlignment.BottomCenter);
        var icons = new List<string> { "garden_eels", "sea_bunny", "axolotl" };
        foreach (var s in PROPS) icons.Add(s.id);
        foreach (var id in icons) Import(template, UI + "olive_" + id + ".png", SpriteAlignment.Center);

        var hoop = AssetDatabase.LoadAssetAtPath<GameObject>(OUT + "Toy_hoop.prefab");
        var rTemplate = hoop.GetComponentInChildren<SpriteRenderer>();
        var glowMat = AssetDatabase.LoadAssetAtPath<Material>(GLOW_MAT);
        var sparks = new[] { Load(ITEMS + "spark_0.png"), Load(ITEMS + "spark_1.png") };

        foreach (var s in PROPS) log.AppendLine(BuildProp(s, rTemplate, glowMat, sparks));
        log.AppendLine(BuildEels(rTemplate));
        log.AppendLine(BuildCritter("sea_bunny", "Sea Bunny", "RARE. A fluffy little sea slug with two black-tipped ears. It inches along the sand and wiggles its ears at you.",
            FishRarity.Rare, 300, 2, 3, 2, 2, .08f, .05f, 2.5f, false, false, rTemplate));
        log.AppendLine(BuildCritter("axolotl", "Axolotl", "ULTRA RARE. A smiley pink axolotl with feathery gills. It waddles about the sand - tap it for a happy little hop.",
            FishRarity.UltraRare, 800, 6, 2, 4, 2, .22f, .07f, 1.5f, true, true, rTemplate));
        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    static string BuildProp(Prop s, SpriteRenderer rt, Material glowMat, Sprite[] sparks)
    {
        var root = new GameObject("Olive_" + s.id);
        var frames = new List<Sprite>();
        for (int i = 0; i < s.frames; i++) frames.Add(Load(ITEMS + s.id + "_" + i + ".png"));
        var body = Part(root, "Body", rt, 0, frames[0]);
        SpriteRenderer glow = null;
        if (s.glow)
        {
            glow = Part(root, "Glow", rt, -1, Load(ITEMS + s.id + "_glow.png"));
            glow.sharedMaterial = glowMat;
            glow.color = new Color(1, 1, 1, s.glowMax);
        }
        var deco = root.AddComponent<Decoration>();
        deco.id = s.id; deco.displayName = s.name; deco.description = s.desc;
        deco.icon = Load(UI + "olive_" + s.id + ".png"); deco.shopArt = deco.icon;
        deco.shellCost = s.shells; deco.pearlCost = s.pearls; deco.soldByOlive = true;
        deco.rarity = s.rarity; deco.mythic = s.mythic;
        deco.startRow = s.row;
        deco.halfWidth = Mathf.Max(.25f, s.w / GRID * .5f); deco.halfHeight = Mathf.Max(.2f, s.h / GRID * .5f);
        deco.floorY = FLOOR_Y; deco.groundY = FLOOR_Y + s.h / GRID * .5f - 2f / GRID;
        deco.minStep = 0; deco.maxStep = 0; deco.startStep = 0;
        var lp = root.AddComponent<LivingProp>();
        lp.style = s.style; lp.body = body; lp.frames = frames.ToArray(); lp.fps = s.fps;
        lp.glow = glow; lp.glowMin = s.glowMin; lp.glowMax = s.glowMax; lp.glowSpeed = s.glowSpeed;
        lp.bubbleEvery = s.bubbleEvery; lp.bubbleFrom = s.bubbleFrom; lp.bubbleSpread = s.bubbleSpread;
        lp.sparkEvery = s.sparkEvery; lp.sparks = sparks; lp.sparkColor = s.spark; lp.sparkArea = s.sparkArea; lp.sparkRise = s.sparkRise; lp.sparkLife = s.sparkLife;
        string path = OUT + "Olive_" + s.id + ".prefab";
        string missing = frames.Exists(x => x == null) || deco.icon == null || (s.glow && glow.sprite == null) ? "  MISSING ART" : "";
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return path + missing;
    }

    static string BuildCritter(string id, string name, string desc, FishRarity rarity, int shells, int pearls, int max, int walk, int idle,
                               float speed, float step, float idleFps, bool blink, bool happy, SpriteRenderer rt)
    {
        var root = new GameObject(name.Replace(" ", ""));
        var r = root.AddComponent<SpriteRenderer>();
        r.sharedMaterial = rt.sharedMaterial; r.sortingLayerName = "Plants"; r.sortingOrder = 24;
        r.sprite = Load(ITEMS + id + "_idle_0.png");
        var c = root.AddComponent<Critter>();
        c.id = id; c.displayName = name; c.description = desc;
        c.icon = Load(UI + "olive_" + id + ".png"); c.shopArt = c.icon;
        c.shellCost = shells; c.pearlCost = pearls; c.soldByOlive = true; c.maxCount = max; c.rarity = rarity;
        var sc = root.AddComponent<SandCritter>();
        sc.prefix = id; sc.walkFrames = walk; sc.idleFrames = idle; sc.speed = speed; sc.stepLength = step; sc.idleFps = idleFps;
        sc.hasBlink = blink; sc.hasHappy = happy;
        string path = OUT + name.Replace(" ", "") + ".prefab";
        string missing = r.sprite == null || c.icon == null ? "  MISSING ART" : "";
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return path + missing;
    }

    // ---------------------------------------------------------------- Olive's garden eels
    static string BuildEels(SpriteRenderer rt)
    {
        string path = OUT + "GardenEels.prefab";
        var root = new GameObject("GardenEels");
        var back = Part(root, "MoundBack", rt, 25, Load(CARE + "eel_mound_back.png"), "Plants");
        var front = Part(root, "MoundFront", rt, 27, Load(CARE + "eel_mound_front.png"), "Plants");
        var eels = new List<GardenEels.Eel>();
        string[] v = { "a", "b", "c" }; int[] holes = { 11, 27, 43 }; int[] heights = { 43, 37, 33 };
        for (int i = 0; i < 3; i++)
        {
            var sr = Part(root, "Eel_" + v[i], rt, 26, Load(CARE + "eel_" + v[i] + "_0.png"), "Plants");
            sr.transform.localPosition = new Vector2((holes[i] - 27) / GRID, 4f / GRID);
            eels.Add(new GardenEels.Eel { sr = sr, variant = v[i], height = heights[i] });
        }
        var crit = root.AddComponent<Critter>();
        crit.id = "garden_eels"; crit.displayName = "Garden Eels";
        crit.description = "ULTRA RARE. A colony of three shy garden eels. They sway in the current, snap at drifting food and duck into the sand when a fish swims too close.";
        crit.icon = Load(UI + "olive_garden_eels.png"); crit.shopArt = crit.icon;
        crit.shellCost = 450; crit.pearlCost = 4; crit.soldByOlive = true;
        crit.maxCount = 2; crit.rarity = FishRarity.UltraRare;
        var ge = root.AddComponent<GardenEels>();
        ge.eels = eels.ToArray(); ge.moundBack = back; ge.moundFront = front;
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return path;
    }

    // ---------------------------------------------------------------- helpers
    static SpriteRenderer Part(GameObject root, string name, SpriteRenderer template, int order, Sprite sprite, string layer = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sharedMaterial = template.sharedMaterial;
        r.sortingLayerID = template.sortingLayerID;
        if (layer != null) r.sortingLayerName = layer;
        r.sortingOrder = order;
        r.sprite = sprite;
        return r;
    }

    static Sprite Load(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

    static void Import(TextureImporter template, string path, SpriteAlignment align)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null || template == null) return;
        var st = new TextureImporterSettings();
        template.ReadTextureSettings(st);
        st.spriteAlignment = (int)align;
        st.spritePivot = align == SpriteAlignment.BottomCenter ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 0.5f);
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
