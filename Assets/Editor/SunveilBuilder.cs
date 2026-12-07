using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Builds the SUNVEIL GOLDFISH species from the sprites sunveil_art.py writes:
//   python sunveil_art.py   then   FINPALS > Build Sunveil Goldfish
// Its frames are drawn at twice the pixel density of the other fish and imported at 64 PPU, so
// it's the same size in the tank with four times the detail. The prefab is a copy of the goldfish
// prefab with its own frames and the FishTank/SunveilShimmer material (veil light + sun crown), and
// WITHOUT ModularFishVisual: the gene-layer renderer is built for 32 PPU species art, so the
// Sunveil always draws its own hand-made sprites. Added to SpeciesRegistry.common (sold in the shop).
public static class SunveilBuilder
{
    const string DIR = "Assets/Art/Fish/Sunveil";
    const string PREFAB = DIR + "/Sunveil_Fish.prefab";
    const string MAT = DIR + "/SunveilShimmer.mat";

    [MenuItem("FINPALS/Build Sunveil Goldfish")]
    public static void Build()
    {
        ImportSprites();
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MAT);
        if (mat == null)
        {
            mat = new Material(Shader.Find("FishTank/SunveilShimmer"));
            AssetDatabase.CreateAsset(mat, MAT);
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB) == null)
            AssetDatabase.CopyAsset("Assets/Art/Fish/Goldfish/Goldfish_Fish.prefab", PREFAB);
        var root = PrefabUtility.LoadPrefabContents(PREFAB);
        try
        {
            root.name = "Sunveil_Fish";
            var mod = root.GetComponent<ModularFishVisual>();
            if (mod != null) Object.DestroyImmediate(mod, true);

            var sr = root.GetComponent<SpriteRenderer>();
            sr.sprite = S("Swim/swim_0");
            sr.sharedMaterial = mat;

            var sw = root.GetComponent<SwimAnimation>();
            sw.swimFrames = Set("Swim", "swim");
            sw.tiltUpSmall = Set("Swim", "tilt_u10"); sw.tiltUpBig = Set("Swim", "tilt_u20");
            sw.tiltDownSmall = Set("Swim", "tilt_d10"); sw.tiltDownBig = Set("Swim", "tilt_d20");
            sw.turnFrames = Seq("Swim", "turn_in", 3); sw.turnOutFrames = Seq("Swim", "turn_out", 3);
            sw.turnFor = S("Swim/swim_0");
            sw.depthSizes = new[] { Frames("Swim/Depth85"), Frames("Swim/Depth70") };

            var sp = root.GetComponent<FishSpecies>();
            sp.id = "sunveil";
            sp.displayName = "Sunveil Goldfish";
            sp.description = "A sunlit goldfish drawn in extra-fine pixels. Light ripples through its see-through veil fins and the sun crown on its shoulder glows.";
            sp.baseHue = 0.08f;
            sp.randomColour = false;
            sp.icon = UI("fish_sunveil"); sp.cardIcon = UI("fish_sunveil_card"); sp.miniIcon = UI("fish_sunveil_mini");
            sp.shopArt = S("shop");
            sp.shellCost = 150; sp.pearlCost = 0;
            sp.names = new[] { "sunny", "marigold", "saffron", "solstice", "honey", "ember", "daybreak", "goldleaf" };

            PrefabUtility.SaveAsPrefabAsset(root, PREFAB);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }

        var reg = AssetDatabase.LoadAssetAtPath<SpeciesRegistry>("Assets/Resources/SpeciesRegistry.asset");
        var fish = AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB).GetComponent<FishSpecies>();
        if (!reg.common.Contains(fish)) { reg.common.Add(fish); EditorUtility.SetDirty(reg); }
        AssetDatabase.SaveAssets();
        Debug.Log("Sunveil Goldfish built: " + PREFAB);
    }

    static void ImportSprites()
    {
        var paths = AssetDatabase.FindAssets("t:Texture2D", new[] { DIR }).Select(AssetDatabase.GUIDToAssetPath)
            .Concat(new[] { "Assets/Resources/UI/fish_sunveil.png", "Assets/Resources/UI/fish_sunveil_card.png", "Assets/Resources/UI/fish_sunveil_mini.png" });
        foreach (var p in paths)
        {
            var ti = AssetImporter.GetAtPath(p) as TextureImporter;
            if (ti == null) continue;
            bool frame = p.Contains("/Swim/");
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = frame ? 64 : 32;          // fish frames: double density
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;   // glint / sun keys must stay exact
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.isReadable = !frame || p.EndsWith("/Swim/swim_0.png");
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
    }

    static Sprite S(string rel) => AssetDatabase.LoadAssetAtPath<Sprite>(DIR + "/" + rel + ".png");
    static Sprite UI(string n) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/UI/" + n + ".png");
    static Sprite[] Seq(string dir, string prefix, int n) => Enumerable.Range(0, n).Select(k => S(dir + "/" + prefix + "_" + k)).ToArray();
    static Sprite[] Set(string dir, string prefix) => Seq(dir, prefix, 8);

    static SwimAnimation.FrameSet Frames(string dir) => new SwimAnimation.FrameSet
    {
        swim = Set(dir, "swim"),
        tiltUpSmall = Set(dir, "tilt_u10"), tiltUpBig = Set(dir, "tilt_u20"),
        tiltDownSmall = Set(dir, "tilt_d10"), tiltDownBig = Set(dir, "tilt_d20"),
        turn = Seq(dir, "turn_in", 3), turnOut = Seq(dir, "turn_out", 3),
    };
}
