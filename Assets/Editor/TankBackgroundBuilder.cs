using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;

// Builds the tank ART PREFABS (no scene edits — placement/wiring is done separately):
//   Tools ▸ Fish Tank ▸ Build Tank Art
//
//   - imports the PNGs (Sprite 2D+UI, Point, uncompressed, PPU 32, maxSize 8192)
//   - slices the 8-frame sheets
//   - looping 8-fps clips + controllers for rays / seagrass / reef
//   - sorting layers  Background < Plants < Default < Foreground
//   - prefabs: TankBackground (Background), Seagrass (Plants, grows/trims), Reef (Foreground)
public static class TankBackgroundBuilder
{
    const string DIR = "Assets/Background";
    const string PREF = "Assets/Prefabs";
    const int PPU = 32;
    const int FPS = 8;

    [MenuItem("Tools/Fish Tank/Build Tank Art")]
    public static void Build()
    {
        EnsureSortingOrder(new[] { "Background", "Plants", "Default", "Foreground" });

        ConfigureTexture(DIR + "/background_static.png", 1, 1);
        ConfigureTexture(DIR + "/light_rays_sheet.png", 8, 1);
        ConfigureTexture(DIR + "/seagrass_sheet.png", 8, 1);
        ConfigureTexture(DIR + "/reef_sheet.png", 8, 1);
        AssetDatabase.Refresh();

        var bg = AssetDatabase.LoadAssetAtPath<Sprite>(DIR + "/background_static.png");
        var rays = LoadSlices(DIR + "/light_rays_sheet.png");
        var grass = LoadSlices(DIR + "/seagrass_sheet.png");
        var reef = LoadSlices(DIR + "/reef_sheet.png");
        if (bg == null || rays.Length == 0 || grass.Length == 0 || reef.Length == 0)
        { Debug.LogError("[TankArt] slices failed rays=" + rays.Length + " grass=" + grass.Length + " reef=" + reef.Length); return; }

        var raysCtrl = BuildLoopController("LightRays", rays);
        var grassCtrl = BuildLoopController("Seagrass", grass);
        var reefCtrl = BuildLoopController("Reef", reef);

        if (!Directory.Exists(PREF)) Directory.CreateDirectory(PREF);
        BuildBackground(bg, rays[0], raysCtrl);
        BuildSeagrass(grass[0], grassCtrl);
        BuildReef(reef[0], reefCtrl);

        AssetDatabase.SaveAssets();
        Debug.Log("[TankArt] Prefabs built: TankBackground, Seagrass, Reef.");
    }

    // ---------------------------------------------------------------- import
    static void ConfigureTexture(string path, int cols, int rows)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) { Debug.LogWarning("[TankArt] no importer: " + path); return; }
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = (cols * rows > 1) ? SpriteImportMode.Multiple : SpriteImportMode.Single;
        imp.filterMode = FilterMode.Point;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.spritePixelsPerUnit = PPU;
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = true;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.maxTextureSize = 8192;
        var s = new TextureImporterSettings();
        imp.ReadTextureSettings(s); s.spriteMeshType = SpriteMeshType.FullRect; s.spriteExtrude = 0;
        imp.SetTextureSettings(s);
        imp.SaveAndReimport();
        if (cols * rows > 1) SliceGrid(path, cols, rows);
    }

    static void SliceGrid(string path, int cols, int rows)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (imp == null || tex == null) return;
        int cw = tex.width / cols, ch = tex.height / rows;
        string bn = Path.GetFileNameWithoutExtension(path);

        var factory = new SpriteDataProviderFactories(); factory.Init();
        var dp = factory.GetSpriteEditorDataProviderFromObject(imp);
        dp.InitSpriteEditorDataProvider();

        var rects = new List<SpriteRect>(); int idx = 0;
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
                rects.Add(new SpriteRect
                {
                    name = bn + "_" + idx++,
                    spriteID = GUID.Generate(),
                    rect = new Rect(c * cw, tex.height - (r + 1) * ch, cw, ch),
                    alignment = SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f),
                });
        dp.SetSpriteRects(rects.ToArray());
        var nid = dp.GetDataProvider<ISpriteNameFileIdDataProvider>();
        if (nid != null) nid.SetNameFileIdPairs(rects.Select(s => new SpriteNameFileIdPair(s.name, s.spriteID)));
        dp.Apply();
        imp.SaveAndReimport();
    }

    static Sprite[] LoadSlices(string path) =>
        AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => Idx(s.name)).ToArray();

    static int Idx(string n) { int u = n.LastIndexOf('_'); return (u >= 0 && int.TryParse(n.Substring(u + 1), out int v)) ? v : 0; }

    // ---------------------------------------------------------------- anim
    static AnimatorController BuildLoopController(string name, Sprite[] frames)
    {
        var clip = new AnimationClip { frameRate = FPS, wrapMode = WrapMode.Loop };
        var bind = new EditorCurveBinding { type = typeof(SpriteRenderer), path = "", propertyName = "m_Sprite" };
        var keys = new ObjectReferenceKeyframe[frames.Length];
        for (int i = 0; i < frames.Length; i++) keys[i] = new ObjectReferenceKeyframe { time = i / (float)FPS, value = frames[i] };
        AnimationUtility.SetObjectReferenceCurve(clip, bind, keys);
        var set = AnimationUtility.GetAnimationClipSettings(clip); set.loopTime = true; AnimationUtility.SetAnimationClipSettings(clip, set);
        AssetDatabase.CreateAsset(clip, DIR + "/" + name + ".anim");
        return AnimatorController.CreateAnimatorControllerAtPathWithClip(DIR + "/" + name + ".controller", clip);
    }

    // ---------------------------------------------------------------- prefabs
    static void BuildBackground(Sprite bg, Sprite rays0, AnimatorController raysCtrl)
    {
        var root = new GameObject("TankBackground");
        AddSprite(root, "Static", bg, "Background", 0);
        var r = AddSprite(root, "LightRays", rays0, "Background", 2);
        r.AddComponent<Animator>().runtimeAnimatorController = raysCtrl;
        root.transform.localScale = Vector3.one;
        PrefabUtility.SaveAsPrefabAsset(root, PREF + "/TankBackground.prefab");
        Object.DestroyImmediate(root);
    }

    static void BuildSeagrass(Sprite grass0, AnimatorController grassCtrl)
    {
        // Seagrass now draws itself procedurally (twisted ribbon blades) — no sprite sheet/Animator.
        var root = new GameObject("Seagrass");
        var sr = root.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Plants"; sr.sortingOrder = 0;
        var sg = root.AddComponent<Seagrass>();
        sg.startHeight = 0.4f; sg.maxWorldHeight = 4f; sg.bedWidth = 2f;
        PrefabUtility.SaveAsPrefabAsset(root, PREF + "/Seagrass.prefab");
        Object.DestroyImmediate(root);
    }

    static void BuildReef(Sprite reef0, AnimatorController reefCtrl)
    {
        var root = new GameObject("Reef");
        var sr = root.AddComponent<SpriteRenderer>();
        sr.sprite = reef0; sr.sortingLayerName = "Foreground"; sr.sortingOrder = 0;
        root.AddComponent<Animator>().runtimeAnimatorController = reefCtrl;
        PrefabUtility.SaveAsPrefabAsset(root, PREF + "/Reef.prefab");
        Object.DestroyImmediate(root);
    }

    static GameObject AddSprite(GameObject parent, string name, Sprite sprite, string layer, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite; sr.sortingLayerName = layer; sr.sortingOrder = order;
        return go;
    }

    // ---------------------------------------------------------------- sorting layers
    static void EnsureSortingOrder(string[] desiredBackToFront)
    {
        var tm = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset").FirstOrDefault();
        if (tm == null) return;
        var so = new SerializedObject(tm);
        var layers = so.FindProperty("m_SortingLayers");

        var ids = new Dictionary<string, int>();
        for (int i = 0; i < layers.arraySize; i++)
        {
            var e = layers.GetArrayElementAtIndex(i);
            ids[e.FindPropertyRelative("name").stringValue] = e.FindPropertyRelative("uniqueID").intValue;
        }
        layers.arraySize = desiredBackToFront.Length;
        for (int i = 0; i < desiredBackToFront.Length; i++)
        {
            var name = desiredBackToFront[i];
            var e = layers.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("name").stringValue = name;
            int id = ids.TryGetValue(name, out var ex) ? ex : (name == "Default" ? 0 : System.Math.Abs(("SL" + name).GetHashCode()));
            e.FindPropertyRelative("uniqueID").intValue = id;
            e.FindPropertyRelative("locked").boolValue = false;
        }
        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
    }
}
