using UnityEditor;
using UnityEngine;

// Builds OLIVE's MIDNIGHT RAY (Resources/CareItems/Stingray.prefab) from stingray_art.py's frames:
// FINPALS > Build Stingray. Imports the frames as 128 PPU point-filtered centred sprites, then makes
// the prefab: SpriteRenderer + additive glow child + Critter (shop) + Stingray (behaviour).
public static class StingrayBuilder
{
    const string CRIT = "Assets/Resources/Critters/", UI = "Assets/Resources/UI/", OUT = "Assets/Resources/CareItems/Stingray.prefab";
    const string GLOW_MAT = "Assets/Art/Decor/GlowSprite.mat";

    [MenuItem("FINPALS/Build Stingray")]
    public static string Build()
    {
        AssetDatabase.Refresh();
        foreach (var guid in AssetDatabase.FindAssets("stingray_ t:Texture2D", new[] { "Assets/Resources/Critters" }))
            Import(AssetDatabase.GUIDToAssetPath(guid));
        Import(UI + "olive_stingray.png");

        var root = new GameObject("Stingray");
        var sr = root.AddComponent<SpriteRenderer>();
        var axo = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/CareItems/Axolotl.prefab");
        if (axo != null) sr.sharedMaterial = axo.GetComponent<SpriteRenderer>().sharedMaterial;
        sr.sprite = Load(CRIT + "stingray_swim_0.png");
        var g = new GameObject("Glow"); g.transform.SetParent(root.transform, false);
        var gr = g.AddComponent<SpriteRenderer>();
        gr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(GLOW_MAT);
        gr.sprite = Load(CRIT + "stingray_glow_swim_0.png");

        var c = root.AddComponent<Critter>();
        c.id = "stingray"; c.displayName = "Midnight Ray";
        c.description = "RARE. A deep-plum stingray with a glowing teal edge. It glides long, slow laps round the whole tank, rippling its wings and trailing light - tap it for a sparkly dash.";
        c.icon = Load(UI + "olive_stingray.png"); c.shopArt = c.icon;
        c.shellCost = 650; c.pearlCost = 4; c.soldByOlive = true; c.maxCount = 1; c.rarity = FishRarity.Rare;
        var ray = root.AddComponent<Stingray>();
        ray.glow = gr;
        string missing = sr.sprite == null || c.icon == null || gr.sharedMaterial == null ? "  MISSING ART/MAT" : "";
        PrefabUtility.SaveAsPrefabAsset(root, OUT);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        return OUT + missing;
    }

    static Sprite Load(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

    static void Import(string path)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return;
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        var st = new TextureImporterSettings();
        imp.ReadTextureSettings(st);
        st.spriteAlignment = (int)SpriteAlignment.Center;
        st.spritePivot = new Vector2(.5f, .5f);
        st.spritePixelsPerUnit = 128;
        st.spriteMeshType = SpriteMeshType.FullRect;
        imp.SetTextureSettings(st);
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.filterMode = FilterMode.Point;
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = true;
        imp.SaveAndReimport();
    }
}
