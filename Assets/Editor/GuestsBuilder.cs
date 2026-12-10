using UnityEditor;
using UnityEngine;

// FINPALS > Import Guests: imports the WILD GUESTS art (guests_art.py) with the same pixel settings as
// the other critters (128 PPU, point filter, centre pivot). The guests need no prefabs: WildGuests spawns
// them from Resources/Guests/<art>_<frame>.png.
public static class GuestsBuilder
{
    [MenuItem("FINPALS/Import Guests")]
    public static string Build()
    {
        AssetDatabase.Refresh();
        var template = (TextureImporter)AssetImporter.GetAtPath("Assets/Resources/Care/shrimp_walk_0.png");
        int n = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Guests" }))
        { Import(template, AssetDatabase.GUIDToAssetPath(guid)); n++; }
        Import(template, "Assets/Resources/UI/guestbook.png");
        AssetDatabase.SaveAssets();
        int missing = 0;
        foreach (var g in WildGuests.GUESTS)
            for (int i = 0; i < g.frames; i++) if (Resources.Load<Sprite>("Guests/" + g.art + "_" + i) == null) missing++;
        return n + " guest textures imported, missing frames: " + missing;
    }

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
