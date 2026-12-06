using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Builds OLIVE's rare / ultra rare / mythic toy prefabs (Resources/CareItems/Toy_<id>.prefab) from the
// art made by toys_art.py, and makes every toy (hoop and ball too) FLOAT where you let go of it.
// Re-run after changing the art or the numbers below:  FINPALS > Build Olive Toys.
// Pixel spots (from the top-left of each sprite) match the drawings in toys_art.py.
public static class ToyPrefabBuilder
{
    class Spec
    {
        public string id, name, desc; public FishToy.Kind kind; public int w, h, shells, pearls, give, xp, players = 1, frames = 1;
        public FishRarity rarity; public bool mythic; public Vector2 aim; public Vector2[] points;
    }

    static readonly Spec[] SPECS =
    {
        new Spec { id = "rings", name = "Bubble Ring Blower", kind = FishToy.Kind.Rings, w = 24, h = 18, frames = 2, aim = new Vector2(21, 4),
            rarity = FishRarity.Rare, shells = 350, pearls = 0, give = 5, xp = 3,
            desc = "A conch that puffs bubble rings. Fish chase the rings and swim right through them." },
        new Spec { id = "slide", name = "Wave Slide", kind = FishToy.Kind.Slide, w = 40, h = 34, aim = new Vector2(20, 17),
            points = new[] { new Vector2(7, 4), new Vector2(37, 27) },
            rarity = FishRarity.Rare, shells = 350, pearls = 0, give = 5, xp = 3,
            desc = "A little playground slide with a coral ladder. Fish hop on at the top and whoosh down the chute." },
        new Spec { id = "pinwheel", name = "Pinwheel Shell", kind = FishToy.Kind.Pinwheel, w = 20, h = 28, frames = 2, aim = new Vector2(10, 9),
            rarity = FishRarity.Rare, shells = 350, pearls = 0, give = 5, xp = 3,
            desc = "A shell pinwheel on a stick. Fish nudge it to make it spin and sparkle." },
        new Spec { id = "drums", name = "Clam Drums", kind = FishToy.Kind.Drums, w = 40, h = 15, aim = new Vector2(20, 6), players = 3,
            points = new[] { new Vector2(7, 4), new Vector2(20, 4), new Vector2(33, 4) },
            rarity = FishRarity.UltraRare, shells = 700, pearls = 5, give = 8, xp = 4,
            desc = "Three singing clams. Fish tap them to play notes - a few fish together play a little tune." },
        new Spec { id = "disco", name = "Disco Pearl", kind = FishToy.Kind.Disco, w = 18, h = 22, frames = 2, aim = new Vector2(9, 8),
            rarity = FishRarity.UltraRare, shells = 700, pearls = 5, give = 8, xp = 4,
            desc = "A mirror pearl. When a fish bops it, flecks of light dance across the whole tank." },
        new Spec { id = "race", name = "Coral Racetrack", kind = FishToy.Kind.Race, w = 56, h = 24, aim = new Vector2(28, 13), players = 2,
            points = new[] { new Vector2(10, 13), new Vector2(46, 13) },
            rarity = FishRarity.UltraRare, shells = 700, pearls = 5, give = 8, xp = 4,
            desc = "Two coral arches. Two fish race through them and the winner gets a little crown." },
        new Spec { id = "moonhoop", name = "Moonstone Hoop", kind = FishToy.Kind.MoonHoop, w = 26, h = 32, frames = 2, aim = new Vector2(13, 11),
            rarity = FishRarity.UltraRare, mythic = true, shells = 1500, pearls = 12, give = 12, xp = 6,
            desc = "MYTHIC. A glowing moonstone ring - fish that swim through it leave a trail of stars." },
        new Spec { id = "comet", name = "Comet Ball", kind = FishToy.Kind.Comet, w = 12, h = 12, frames = 2, aim = new Vector2(6, 6),
            rarity = FishRarity.UltraRare, mythic = true, shells = 1500, pearls = 12, give = 12, xp = 6,
            desc = "MYTHIC. Bop it and it streaks up through the water with a glowing comet tail." },
        new Spec { id = "harp", name = "Tide Harp", kind = FishToy.Kind.Harp, w = 30, h = 32, frames = 2, aim = new Vector2(15, 17), players = 3,
            points = new[] { new Vector2(8, 17), new Vector2(12, 17), new Vector2(17, 17), new Vector2(21, 17) },
            rarity = FishRarity.UltraRare, mythic = true, shells = 1500, pearls = 12, give = 12, xp = 6,
            desc = "MYTHIC. Fish glide across its strings to make them chime. Three fish together play a chord." },
        new Spec { id = "geyser", name = "Pearl Geyser", kind = FishToy.Kind.Geyser, w = 26, h = 16, frames = 2, aim = new Vector2(13, 6),
            rarity = FishRarity.UltraRare, mythic = true, shells = 1500, pearls = 12, give = 12, xp = 6,
            desc = "MYTHIC. Fish nudge the vent for a column of bubbles - and once a day a pearl pops out." },
    };

    const float PPU = 32f, FLOOR_Y = -4.06f;
    const string CARE = "Assets/Resources/Care/", UI = "Assets/Resources/UI/", ART = "Assets/Art/Care/", OUT = "Assets/Resources/CareItems/";

    [MenuItem("FINPALS/Build Olive Toys")]
    public static string Build()
    {
        AssetDatabase.Refresh();
        var log = new System.Text.StringBuilder();
        // import settings copied from the hoop's own art
        var toyTemplate = (TextureImporter)AssetImporter.GetAtPath(CARE + "toy_hoop.png");
        var uiTemplate = (TextureImporter)AssetImporter.GetAtPath(UI + "olive_toy_hoop.png");
        var artTemplate = (TextureImporter)AssetImporter.GetAtPath(ART + "toy_hoop_art.png");
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Care" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            string f = System.IO.Path.GetFileName(p);
            if (f.StartsWith("toy_") && !f.StartsWith("toy_hoop") && !f.StartsWith("toy_ball")) Copy(toyTemplate, p, SpriteAlignment.BottomCenter);
            else if (f.StartsWith("fx_")) Copy(toyTemplate, p, SpriteAlignment.Center);
        }
        foreach (var s in SPECS)
        {
            Copy(uiTemplate, UI + "olive_toy_" + s.id + ".png", null);
            Copy(artTemplate, ART + "toy_" + s.id + "_art.png", null);
        }

        var hoop = AssetDatabase.LoadAssetAtPath<GameObject>(OUT + "Toy_hoop.prefab");
        var bodyTemplate = hoop.GetComponentInChildren<SpriteRenderer>();

        foreach (var s in SPECS)
        {
            var root = new GameObject("Toy_" + s.id);
            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(root.transform, false);
            float halfH = s.h / PPU * 0.5f, halfW = s.w / PPU * 0.5f;
            bodyGo.transform.localPosition = new Vector3(0f, -halfH, 0f);
            var body = bodyGo.AddComponent<SpriteRenderer>();
            CopyRenderer(bodyTemplate, body);
            var frames = new List<Sprite>();
            for (int i = 0; i < s.frames; i++) frames.Add(Load(CARE + "toy_" + s.id + (i == 0 ? "" : "_" + i) + ".png"));
            body.sprite = frames[0];

            var deco = root.AddComponent<Decoration>();
            deco.id = "toy_" + s.id; deco.displayName = s.name; deco.description = s.desc;
            deco.icon = Load(UI + "olive_toy_" + s.id + ".png");
            deco.shopArt = Load(ART + "toy_" + s.id + "_art.png");
            deco.shellCost = s.shells; deco.pearlCost = s.pearls; deco.soldByOlive = true;
            deco.groundY = FLOOR_Y + halfH; deco.floorY = FLOOR_Y; deco.startRow = Decoration.Row.Middle;
            deco.halfWidth = Mathf.Max(0.25f, halfW); deco.halfHeight = Mathf.Max(0.2f, halfH);
            deco.minStep = 0; deco.maxStep = 0; deco.startStep = 0;
            deco.floats = true; deco.rarity = s.rarity; deco.mythic = s.mythic;

            var toy = root.AddComponent<FishToy>();
            toy.kind = s.kind; toy.body = body; toy.frames = frames.ToArray();
            toy.aim = Local(s, s.aim);
            if (s.points != null) { toy.points = new Vector2[s.points.Length]; for (int i = 0; i < s.points.Length; i++) toy.points[i] = Local(s, s.points[i]); }
            toy.shells = s.give; toy.xp = s.xp; toy.players = s.players;

            if (s.kind == FishToy.Kind.Drums)
            {
                // the three clams sit on the sand bank, each its own sprite (closed / open)
                var parts = new List<SpriteRenderer>(); var pf = new List<Sprite>();
                string[] n = { "a", "b", "c" };
                for (int i = 0; i < 3; i++)
                {
                    var c = new GameObject("Clam" + i);
                    c.transform.SetParent(root.transform, false);
                    c.transform.localPosition = new Vector3((7 + i * 13 - s.w * 0.5f) / PPU, (s.h * 0.5f - 12f) / PPU, 0f);
                    var r = c.AddComponent<SpriteRenderer>();
                    CopyRenderer(bodyTemplate, r);
                    r.sortingOrder = body.sortingOrder + 1;
                    pf.Add(Load(CARE + "toy_drums_clam_" + n[i] + "0.png")); pf.Add(Load(CARE + "toy_drums_clam_" + n[i] + "1.png"));
                    r.sprite = pf[i * 2];
                    parts.Add(r);
                }
                toy.parts = parts.ToArray(); toy.partFrames = pf.ToArray();
            }

            string path = OUT + "Toy_" + s.id + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            log.AppendLine(path + (frames.Exists(x => x == null) || deco.icon == null || deco.shopArt == null ? "  MISSING ART" : ""));
        }

        // every toy floats where you let go of it - the hoop and the ball too
        foreach (var id in new[] { "hoop", "ball" })
        {
            string p = OUT + "Toy_" + id + ".prefab";
            var go = PrefabUtility.LoadPrefabContents(p);
            go.GetComponent<Decoration>().floats = true;
            PrefabUtility.SaveAsPrefabAsset(go, p);
            PrefabUtility.UnloadPrefabContents(go);
        }
        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    // pixel spot (from the sprite's top-left) -> local position (the root sits at the sprite's middle)
    static Vector2 Local(Spec s, Vector2 px) => new Vector2((px.x - s.w * 0.5f) / PPU, (s.h * 0.5f - px.y) / PPU);

    static Sprite Load(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

    static void CopyRenderer(SpriteRenderer from, SpriteRenderer to)
    {
        to.sharedMaterial = from.sharedMaterial;
        to.sortingLayerID = from.sortingLayerID;
        to.sortingOrder = from.sortingOrder;
    }

    static void Copy(TextureImporter template, string path, SpriteAlignment? align)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null || template == null) return;
        var st = new TextureImporterSettings();
        template.ReadTextureSettings(st);
        if (align.HasValue) { st.spriteAlignment = (int)align.Value; st.spritePivot = align.Value == SpriteAlignment.BottomCenter ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 0.5f); }
        imp.SetTextureSettings(st);
        imp.textureCompression = template.textureCompression;
        imp.filterMode = template.filterMode;
        imp.mipmapEnabled = false;
        imp.SaveAndReimport();
    }
}
