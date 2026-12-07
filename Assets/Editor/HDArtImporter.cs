using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// The Unity half of the HD art pipeline (hd_pipeline.py upscales the PNGs 4x and lists them in
// ArtSource/hd_manifest.json). This sets each one to PPU = 1x PPU * scale so it keeps its size in
// the world with 4x the detail, and makes sure the max texture size doesn't shrink it back down.
// Idempotent: run it after every hd_pipeline.py run.
public static class HDArtImporter
{
    [System.Serializable] class Item { public string path; public float ppu1x = 32; public int scale = 4; public string mode; }
    [System.Serializable] class Manifest { public List<Item> items = new List<Item>(); }

    public const string ManifestPath = "ArtSource/hd_manifest.json";

    [MenuItem("FINPALS/HD/Apply HD Import Settings")]
    public static void ApplyMenu() => Debug.Log(Apply());

    public static string Apply()
    {
        if (!File.Exists(ManifestPath)) return "HD: no manifest at " + ManifestPath;
        var man = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));
        int changed = 0, missing = 0, sheets = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var it in man.items)
            {
                var ti = AssetImporter.GetAtPath(it.path) as TextureImporter;
                if (ti == null) { missing++; continue; }
                // native painters write whole animation frames: one full-frame, centred sprite each
                // (a new PNG can arrive auto-sliced into a trimmed sprite, which makes the fish jump)
                if (it.mode == "native" && ti.spriteImportMode != SpriteImportMode.Single)
                { ti.spriteImportMode = SpriteImportMode.Single; ti.spritePivot = new Vector2(.5f, .5f); ti.SaveAndReimport(); changed++; }
                else if (ti.spriteImportMode == SpriteImportMode.Multiple) { sheets++; Debug.LogWarning("HD: sprite sheet needs rect scaling: " + it.path); }
                float ppu = it.ppu1x * it.scale;
                bool dirty = false;
                if (!Mathf.Approximately(ti.spritePixelsPerUnit, ppu))
                {
                    if (ti.spriteBorder != Vector4.zero) ti.spriteBorder *= ppu / ti.spritePixelsPerUnit;   // 9-slice borders scale with the art
                    ti.spritePixelsPerUnit = ppu; dirty = true;
                }
                ti.GetSourceTextureWidthAndHeight(out int w, out int h);
                int need = Mathf.NextPowerOfTwo(Mathf.Max(w, h));
                if (ti.maxTextureSize < need) { ti.maxTextureSize = Mathf.Min(8192, need); dirty = true; }
                foreach (var plat in new[] { "iPhone", "Android", "Standalone" })
                {
                    var ps = ti.GetPlatformTextureSettings(plat);
                    if (ps.overridden && ps.maxTextureSize < need) { ps.maxTextureSize = Mathf.Min(8192, need); ti.SetPlatformTextureSettings(ps); dirty = true; }
                }
                if (ti.filterMode != FilterMode.Point) { ti.filterMode = FilterMode.Point; dirty = true; }
                if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                if (dirty) { ti.SaveAndReimport(); changed++; }
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }
        AssetDatabase.Refresh();
        return $"HD import: {man.items.Count} in manifest, {changed} updated, {missing} missing, {sheets} sheets";
    }
}
