using System.IO;
using UnityEditor;
using UnityEngine;

// Auto-slices a transparent side-profile fish into body + tail + dorsal fin + lower
// fin, saves the parts with joint pivots, and assembles a rigged prefab
// (SpriteRenderer body + child parts + FishController/FishState/SwimAnimation).
//
//   Tools ▸ Fish Tank ▸ Fish Slicer   (window with all knobs + Preview / Build)
//
// Heuristic cuts are driven by fraction settings; use Preview first to check the
// boundaries and tweak fractions if a cut looks wrong before Building.
public static class FishSlicer
{
    [System.Serializable]
    public class Config
    {
        public string species = "Goldfish";
        public string srcPath = "Assets/Art/Fish/Goldfish/goldfish_src.png";
        public bool faceRight = true;

        public float tailFrac = 0.28f;   // rear fraction of length -> tail
        public float dorsalX0 = 0.30f, dorsalX1 = 0.60f, dorsalY = 0.58f;  // upper fin rect / baseline
        public float pecX0 = 0.30f, pecX1 = 0.56f, pecY = 0.42f;           // lower fin rect / baseline
        public int overlapPx = 5;
        public int sealBand = 6;   // px of each fin's ROOT left attached to the body so a
                                   // rotating fin never opens a transparent seam at its base
        public int fillReach = 12; // px of body-colour "collar" grown into the carved fin
                                   // areas, so a rotating fin has solid body behind its joint
                                   // (background can never show through the gap)

        public float targetWorldLength = 1.6f;
        public bool pointFilter = true;
        public string sortingLayer = "Default";
        public int bodyOrder = 0;
        public int alphaThreshold = 12;
    }

    // ---- source loading / trim ----------------------------------------------
    static Color32[] Load(Config c, out int w, out int h)
    {
        string full = Path.GetFullPath(c.srcPath);
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(full));         // always readable
        w = tex.width; h = tex.height;
        var px = tex.GetPixels32();                      // (0,0) bottom-left, y up
        if (!c.faceRight)                                // mirror so internal math is "faces right"
        {
            var m = new Color32[px.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) m[y * w + (w - 1 - x)] = px[y * w + x];
            px = m;
        }
        Object.DestroyImmediate(tex);
        return px;
    }

    static bool A(Color32[] p, int w, int x, int y, int th) => p[y * w + x].a > th;

    static RectInt Trim(Color32[] p, int w, int h, int th)
    {
        int x0 = w, y0 = h, x1 = -1, y1 = -1;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (A(p, w, x, y, th)) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
        return new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
    }

    // trimmed pixel array
    static Color32[] Crop(Color32[] p, int w, RectInt r)
    {
        var o = new Color32[r.width * r.height];
        for (int y = 0; y < r.height; y++)
            for (int x = 0; x < r.width; x++) o[y * r.width + x] = p[(r.y + y) * w + (r.x + x)];
        return o;
    }

    static int ColumnCenterY(Color32[] p, int w, int h, int x, int th)
    {
        int lo = -1, hi = -1;
        for (int y = 0; y < h; y++) if (p[y * w + x].a > th) { if (lo < 0) lo = y; hi = y; }
        return lo < 0 ? h / 2 : (lo + hi) / 2;
    }

    struct Cuts { public int jointX, tailCY, dX0, dX1, jYd, dCX, pX0, pX1, jYp, pCX; }

    static Cuts Compute(Config c, Color32[] tp, int tw, int th)
    {
        var k = new Cuts();
        k.jointX = Mathf.Clamp(Mathf.RoundToInt(c.tailFrac * tw), 2, tw - 2);
        k.tailCY = ColumnCenterY(tp, tw, th, Mathf.Clamp(k.jointX, 0, tw - 1), c.alphaThreshold);
        k.dX0 = Mathf.RoundToInt(c.dorsalX0 * tw); k.dX1 = Mathf.RoundToInt(c.dorsalX1 * tw);
        k.jYd = Mathf.RoundToInt(c.dorsalY * th); k.dCX = (k.dX0 + k.dX1) / 2;
        k.pX0 = Mathf.RoundToInt(c.pecX0 * tw); k.pX1 = Mathf.RoundToInt(c.pecX1 * tw);
        k.jYp = Mathf.RoundToInt(c.pecY * th); k.pCX = (k.pX0 + k.pX1) / 2;
        return k;
    }

    // ---- PREVIEW -------------------------------------------------------------
    public static string Preview(Config c)
    {
        var px = Load(c, out int w, out int h);
        var r = Trim(px, w, h, c.alphaThreshold);
        var tp = Crop(px, w, r); int tw = r.width, th = r.height;
        var k = Compute(c, tp, tw, th);

        // composite on dark, draw cut guides
        var img = new Color32[tw * th];
        for (int i = 0; i < img.Length; i++)
        {
            var s = tp[i]; byte a = s.a;
            img[i] = new Color32((byte)(s.r * a / 255 + 18 * (255 - a) / 255),
                                 (byte)(s.g * a / 255 + 20 * (255 - a) / 255),
                                 (byte)(s.b * a / 255 + 26 * (255 - a) / 255), 255);
        }
        void VLine(int x, Color32 col) { if (x < 0 || x >= tw) return; for (int y = 0; y < th; y++) img[y * tw + x] = col; }
        void HSeg(int y, int x0, int x1, Color32 col) { if (y < 0 || y >= th) return; for (int x = Mathf.Max(0, x0); x < Mathf.Min(tw, x1); x++) img[y * tw + x] = col; }
        var cyan = new Color32(0, 240, 240, 255); var mag = new Color32(255, 60, 220, 255); var yel = new Color32(255, 220, 40, 255);
        VLine(k.jointX, cyan);                                   // tail joint
        VLine(k.dX0, mag); VLine(k.dX1, mag); HSeg(k.jYd, k.dX0, k.dX1, mag);   // dorsal rect base
        VLine(k.pX0, yel); VLine(k.pX1, yel); HSeg(k.jYp, k.pX0, k.pX1, yel);   // pectoral rect base

        var outTex = new Texture2D(tw, th, TextureFormat.RGBA32, false);
        outTex.SetPixels32(img); outTex.Apply();
        string dir = "Assets/Art/Fish/" + c.species; Directory.CreateDirectory(dir);
        string outPath = dir + "/_cuts_preview.png";
        File.WriteAllBytes(Path.GetFullPath(outPath), outTex.EncodeToPNG());
        Object.DestroyImmediate(outTex);
        AssetDatabase.ImportAsset(outPath);

        return $"[FishSlicer] preview: trimmed {tw}x{th} | tail jointX={k.jointX} (cyan) tailCenterY={k.tailCY} | " +
               $"dorsal x[{k.dX0}..{k.dX1}] baseY={k.jYd} (magenta) | pectoral x[{k.pX0}..{k.pX1}] baseY={k.jYp} (yellow) | -> {outPath}";
    }

    // ---- BUILD ---------------------------------------------------------------
    public static string Build(Config c)
    {
        var px = Load(c, out int w, out int h);
        var r = Trim(px, w, h, c.alphaThreshold);
        var tp = Crop(px, w, r); int tw = r.width, th = r.height;
        var k = Compute(c, tp, tw, th);
        int ov = c.overlapPx;
        float ppu = tw / Mathf.Max(0.1f, c.targetWorldLength);
        int maxSize = Mathf.NextPowerOfTwo(Mathf.Max(tw, th));
        string dir = "Assets/Art/Fish/" + c.species; Directory.CreateDirectory(dir);

        // ----- BODY (silhouette minus the parts, but each fin's ROOT stub kept) -----
        // Leaving `sealBand` px of the fin base attached to the body means a rotating
        // fin pivots out of its own stub instead of off a bare hole edge, so no
        // transparent line ever opens at the joint.
        int seal = Mathf.Max(0, c.sealBand);
        var body = (Color32[])tp.Clone();
        for (int y = 0; y < th; y++) for (int x = 0; x < k.jointX - seal; x++) body[y * tw + x].a = 0;          // tail (keep peduncle stub)
        for (int y = k.jYd + seal; y < th; y++) for (int x = k.dX0; x < k.dX1; x++) body[y * tw + x].a = 0;     // dorsal (keep base stub)
        for (int y = 0; y < k.jYp - seal; y++) for (int x = k.pX0; x < k.pX1; x++) body[y * tw + x].a = 0;      // lower fin (keep base stub)

        // ----- inpaint a body-colour collar into the carved fin areas -----
        // Extend the body a few px into where each fin was, sampling a clean interior
        // body colour (not the dark outline), so when a fin rotates there is solid body
        // behind its joint and the tank background can never clip through the gap.
        int reach = Mathf.Max(0, c.fillReach);
        int thr = c.alphaThreshold;
        // dorsal: fill upward past the stub
        for (int x = k.dX0; x < k.dX1; x++)
        {
            Color32 col = default(Color32); bool has = false;
            for (int s = 2; s < 12 && !has; s++) { int yy = k.jYd - s; if (yy >= 0 && body[yy * tw + x].a > 0) { col = body[yy * tw + x]; has = true; } }
            if (!has) continue; col.a = 255;
            for (int y = k.jYd + seal; y < Mathf.Min(th, k.jYd + seal + reach); y++)
            { int i = y * tw + x; if (body[i].a == 0 && tp[i].a > thr) body[i] = col; }
        }
        // pectoral: fill downward past the stub
        for (int x = k.pX0; x < k.pX1; x++)
        {
            Color32 col = default(Color32); bool has = false;
            for (int s = 2; s < 12 && !has; s++) { int yy = k.jYp + s; if (yy < th && body[yy * tw + x].a > 0) { col = body[yy * tw + x]; has = true; } }
            if (!has) continue; col.a = 255;
            for (int y = Mathf.Max(0, k.jYp - seal - reach); y < k.jYp - seal; y++)
            { int i = y * tw + x; if (body[i].a == 0 && tp[i].a > thr) body[i] = col; }
        }
        // tail: fill leftward past the stub (only along rows where the body exists)
        for (int y = 0; y < th; y++)
        {
            Color32 col = default(Color32); bool has = false;
            for (int s = 2; s < 14 && !has; s++) { int xx = k.jointX + s; if (xx < tw && body[y * tw + xx].a > 0) { col = body[y * tw + xx]; has = true; } }
            if (!has) continue; col.a = 255;
            for (int x = Mathf.Max(0, k.jointX - seal - reach); x < k.jointX - seal; x++)
            { int i = y * tw + x; if (body[i].a == 0 && tp[i].a > thr) body[i] = col; }
        }

        // ----- parts (copy region incl. overlap into body) -----
        var tail = Region(tp, tw, th, 0, 0, k.jointX + ov, th, out int twx, out int twy);
        var dor = Region(tp, tw, th, k.dX0, Mathf.Max(0, k.jYd - ov), k.dX1, th, out int dwx, out int dwy);
        var pec = Region(tp, tw, th, k.pX0, 0, k.pX1, Mathf.Min(th, k.jYp + ov), out int pwx, out int pwy);

        // pivots (normalised, y up) at the joint inside each region
        Vector2 bodyPiv = new Vector2(0.5f, 0.5f);
        Vector2 tailPiv = new Vector2((float)k.jointX / twx, (float)k.tailCY / twy);
        Vector2 dorPiv = new Vector2((float)(k.dCX - k.dX0) / dwx, (float)(k.jYd - Mathf.Max(0, k.jYd - ov)) / dwy);
        Vector2 pecPiv = new Vector2((float)(k.pCX - k.pX0) / pwx, (float)k.jYp / pwy);

        SavePng(dir + "/body.png", body, tw, th);
        SavePng(dir + "/tail.png", tail, twx, twy);
        SavePng(dir + "/dorsal.png", dor, dwx, dwy);
        SavePng(dir + "/pectoral.png", pec, pwx, pwy);
        AssetDatabase.Refresh();

        Import(dir + "/body.png", bodyPiv, true, ppu, c.pointFilter, maxSize);
        Import(dir + "/tail.png", tailPiv, false, ppu, c.pointFilter, maxSize);
        Import(dir + "/dorsal.png", dorPiv, false, ppu, c.pointFilter, maxSize);
        Import(dir + "/pectoral.png", pecPiv, false, ppu, c.pointFilter, maxSize);

        var sBody = AssetDatabase.LoadAssetAtPath<Sprite>(dir + "/body.png");
        var sTail = AssetDatabase.LoadAssetAtPath<Sprite>(dir + "/tail.png");
        var sDor = AssetDatabase.LoadAssetAtPath<Sprite>(dir + "/dorsal.png");
        var sPec = AssetDatabase.LoadAssetAtPath<Sprite>(dir + "/pectoral.png");

        // joint local positions relative to body centre (pivot 0.5,0.5)
        Vector3 LP(int sx, int sy) => new Vector3((sx - tw * 0.5f) / ppu, (sy - th * 0.5f) / ppu, 0f);

        var root = new GameObject(c.species + "_Fish");
        var bsr = root.AddComponent<SpriteRenderer>();
        bsr.sprite = sBody; bsr.sortingLayerName = c.sortingLayer; bsr.sortingOrder = c.bodyOrder;
        root.AddComponent<FishState>();
        root.AddComponent<FishController>();
        var swim = root.AddComponent<SwimAnimation>();

        var tailGO = Child(root, "Tail", sTail, c.sortingLayer, c.bodyOrder - 1, LP(k.jointX, k.tailCY));
        var dorGO = Child(root, "DorsalFin", sDor, c.sortingLayer, c.bodyOrder + 1, LP(k.dCX, k.jYd));
        var pecGO = Child(root, "PectoralFin", sPec, c.sortingLayer, c.bodyOrder + 1, LP(k.pCX, k.jYp));

        swim.tail = new SwimAnimation.Part { tr = tailGO.transform, sr = tailGO.GetComponent<SpriteRenderer>(), amplitudeDeg = 15f, speed = 5f, phase = 0f };
        swim.dorsal = new SwimAnimation.Part { tr = dorGO.transform, sr = dorGO.GetComponent<SpriteRenderer>(), amplitudeDeg = 8f, speed = 7f, phase = 0.7f };
        swim.pectoral = new SwimAnimation.Part { tr = pecGO.transform, sr = pecGO.GetComponent<SpriteRenderer>(), amplitudeDeg = 9f, speed = 8f, phase = 1.6f };

        string prefabPath = dir + "/" + c.species + "_Fish.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();

        return $"[FishSlicer] built {prefabPath} | ppu={ppu:0.0} bodyLen={tw / ppu:0.00}u | parts tail/dorsal/pectoral saved in {dir}";
    }

    static Color32[] Region(Color32[] p, int w, int h, int x0, int y0, int x1, int y1, out int rw, out int rh)
    {
        x0 = Mathf.Clamp(x0, 0, w); x1 = Mathf.Clamp(x1, 0, w); y0 = Mathf.Clamp(y0, 0, h); y1 = Mathf.Clamp(y1, 0, h);
        rw = Mathf.Max(1, x1 - x0); rh = Mathf.Max(1, y1 - y0);
        var o = new Color32[rw * rh];
        for (int y = 0; y < rh; y++)
            for (int x = 0; x < rw; x++) o[y * rw + x] = p[(y0 + y) * w + (x0 + x)];
        return o;
    }

    static void SavePng(string path, Color32[] px, int w, int h)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.SetPixels32(px); t.Apply();
        File.WriteAllBytes(Path.GetFullPath(path), t.EncodeToPNG());
        Object.DestroyImmediate(t);
    }

    static void Import(string path, Vector2 pivot, bool center, float ppu, bool point, int maxSize)
    {
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.mipmapEnabled = false; imp.alphaIsTransparency = true; imp.isReadable = false;
        imp.filterMode = point ? FilterMode.Point : FilterMode.Bilinear;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.spritePixelsPerUnit = ppu; imp.maxTextureSize = Mathf.Clamp(maxSize, 32, 8192); imp.wrapMode = TextureWrapMode.Clamp;
        var s = new TextureImporterSettings(); imp.ReadTextureSettings(s);
        s.spriteAlignment = (int)(center ? SpriteAlignment.Center : SpriteAlignment.Custom);
        s.spritePivot = pivot; s.spriteMeshType = SpriteMeshType.FullRect; s.spriteExtrude = 0;
        imp.SetTextureSettings(s);
        imp.SaveAndReimport();
    }

    static GameObject Child(GameObject parent, string name, Sprite sprite, string layer, int order, Vector3 lp)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = lp;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite; sr.sortingLayerName = layer; sr.sortingOrder = order;
        return go;
    }
}
