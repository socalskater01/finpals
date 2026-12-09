using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Builds the three DIVE-ONLY species (Lanternfin, Starbelly, Ghostwing) from the art dive_fish_art.py
// writes:   python dive_fish_art.py   then   FINPALS > Build Dive Fish
// Each is a copy of the goldfish prefab without ModularFishVisual (it draws its own hand-made frames),
// with its own FishTank/SunveilShimmer material whose _SunKey / _GlintKey are that fish's glow colours
// (ArtSource/dive_fish_keys.json), so its lure / star spots / pearl spots breathe and twinkle.
// They go in SpeciesRegistry.dive: never sold, they only hatch from deep-sea eggs (Dives / DiveEgg).
// Also imports the dive UI art (dive_art.py): Resources/UI/dive_helmet, sea_glass, map_piece, Resources/Dive/*.
public static class DiveFishBuilder
{
    class Def
    {
        public string id, folder, display, description; public float hue; public string[] names;
    }

    static readonly Def[] Defs =
    {
        new Def { id = "lanternfin", folder = "Lanternfin", display = "Lanternfin", hue = 0.78f,
            description = "Found only in the deep. A little lantern on a stalk glows over its head, and a row of teal freckles lights up its side.",
            names = new[] { "lumen", "wick", "glimmer", "beacon", "nyx", "flicker", "ember", "candle" } },
        new Def { id = "starbelly", folder = "Starbelly", display = "Starbelly", hue = 0.72f,
            description = "A silvery hatchet of a fish from the Abyss. The gold star spots along its belly glow like a night sky.",
            names = new[] { "astra", "orion", "nova", "twinkle", "vega", "comet", "lyra", "sirius" } },
        new Def { id = "ghostwing", folder = "Ghostwing", display = "Ghostwing", hue = 0.7f,
            description = "The rarest diver's find, from the bottom of the Trench. Its see-through wing fins drift like silk and its pearl spots shimmer.",
            names = new[] { "wisp", "opal", "phantom", "veil", "moth", "pearl", "misty", "boo" } },
    };

    [System.Serializable] class Keys { public float[] sun, glint, glow, flash; }

    [MenuItem("FINPALS/Build Dive Fish")]
    public static void Build()
    {
        ImportDiveUI();
        var reg = AssetDatabase.LoadAssetAtPath<SpeciesRegistry>("Assets/Resources/SpeciesRegistry.asset");
        var json = File.Exists("ArtSource/dive_fish_keys.json") ? File.ReadAllText("ArtSource/dive_fish_keys.json") : "{}";
        foreach (var d in Defs)
        {
            string dir = "Assets/Art/Fish/" + d.folder, prefab = dir + "/" + d.folder + "_Fish.prefab", matPath = dir + "/" + d.folder + "Glow.mat";
            ImportFish(dir, d.id);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(Shader.Find("FishTank/SunveilShimmer")); AssetDatabase.CreateAsset(mat, matPath); }
            var k = KeysFor(json, d.id);
            if (k != null)
            {
                mat.SetColor("_SunKey", C(k.sun)); mat.SetColor("_SunGlow", C(k.flash));
                mat.SetColor("_GlintKey", C(k.glint)); mat.SetColor("_GlintColor", C(k.flash));
                EditorUtility.SetDirty(mat);
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefab) == null)
                AssetDatabase.CopyAsset("Assets/Art/Fish/Goldfish/Goldfish_Fish.prefab", prefab);
            var root = PrefabUtility.LoadPrefabContents(prefab);
            try
            {
                root.name = d.folder + "_Fish";
                var mod = root.GetComponent<ModularFishVisual>();
                if (mod != null) Object.DestroyImmediate(mod, true);
                var sr = root.GetComponent<SpriteRenderer>();
                sr.sprite = S(dir, "Swim/swim_0");
                sr.sharedMaterial = mat;
                var sw = root.GetComponent<SwimAnimation>();
                sw.swimFrames = Seq(dir, "Swim/swim", 8);
                sw.tiltUpSmall = sw.tiltUpBig = sw.tiltDownSmall = sw.tiltDownBig = new Sprite[0];
                sw.turnFrames = Seq(dir, "Swim/turn_in", 4); sw.turnOutFrames = Seq(dir, "Swim/turn_out", 4);
                sw.turnFor = S(dir, "Swim/swim_0");
                sw.depthSizes = new SwimAnimation.FrameSet[0];
                var sp = root.GetComponent<FishSpecies>();
                sp.id = d.id; sp.displayName = d.display; sp.description = d.description;
                sp.baseHue = d.hue; sp.randomColour = false;
                sp.icon = UI("fish_" + d.id); sp.cardIcon = UI("fish_" + d.id + "_card"); sp.miniIcon = UI("fish_" + d.id + "_mini");
                sp.shopArt = S(dir, "shop");
                sp.shellCost = 0; sp.pearlCost = 0;
                sp.names = d.names;
                PrefabUtility.SaveAsPrefabAsset(root, prefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            var fish = AssetDatabase.LoadAssetAtPath<GameObject>(prefab).GetComponent<FishSpecies>();
            if (!reg.dive.Contains(fish)) { reg.dive.Add(fish); EditorUtility.SetDirty(reg); }
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Dive fish built: " + string.Join(", ", Defs.Select(d => d.display)));
    }

    static Keys KeysFor(string json, string id)
    {
        // tiny parse: the block for "id": { ... } handed to JsonUtility
        int i = json.IndexOf("\"" + id + "\"");
        if (i < 0) return null;
        int a = json.IndexOf('{', i), depth = 0, b = a;
        for (; b < json.Length; b++) { if (json[b] == '{') depth++; else if (json[b] == '}' && --depth == 0) break; }
        return JsonUtility.FromJson<Keys>(json.Substring(a, b - a + 1));
    }
    static Color C(float[] v) => v != null && v.Length >= 3 ? new Color(v[0] / 255f, v[1] / 255f, v[2] / 255f, 1f) : Color.white;

    static void ImportFish(string dir, string id)
    {
        var paths = AssetDatabase.FindAssets("t:Texture2D", new[] { dir }).Select(AssetDatabase.GUIDToAssetPath)
            .Concat(new[] { "", "_card", "_mini" }.Select(s => "Assets/Resources/UI/fish_" + id + s + ".png"));
        foreach (var p in paths) Import(p, !p.Contains("/Swim/") || p.EndsWith("/Swim/swim_0.png"));
    }

    static void ImportDiveUI()
    {
        AssetDatabase.Refresh();
        var paths = new List<string> { "Assets/Resources/UI/dive_helmet.png", "Assets/Resources/UI/sea_glass.png", "Assets/Resources/UI/map_piece.png" };
        paths.AddRange(AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Dive" }).Select(AssetDatabase.GUIDToAssetPath));
        foreach (var p in paths) Import(p, false);
    }

    static void Import(string p, bool readable)
    {
        var ti = AssetImporter.GetAtPath(p) as TextureImporter;
        if (ti == null) return;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = 128;
        ti.filterMode = FilterMode.Point;
        ti.textureCompression = TextureImporterCompression.Uncompressed;   // glow keys must stay exact
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = false;
        ti.isReadable = readable;
        var st = new TextureImporterSettings(); ti.ReadTextureSettings(st);
        st.spriteAlignment = (int)SpriteAlignment.Center; st.spriteMeshType = SpriteMeshType.FullRect;
        ti.SetTextureSettings(st);
        foreach (var plat in new[] { "iPhone", "Android", "Standalone" })
        {
            var ps = ti.GetPlatformTextureSettings(plat);
            ps.overridden = false; ti.SetPlatformTextureSettings(ps);
        }
        ti.SaveAndReimport();
    }

    static Sprite S(string dir, string rel) => AssetDatabase.LoadAssetAtPath<Sprite>(dir + "/" + rel + ".png");
    static Sprite UI(string n) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/UI/" + n + ".png");
    static Sprite[] Seq(string dir, string prefix, int n) => Enumerable.Range(0, n).Select(k => S(dir, prefix + "_" + k)).ToArray();
}
