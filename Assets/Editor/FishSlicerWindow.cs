using UnityEditor;
using UnityEngine;

// Tools ▸ Fish Tank ▸ Fish Slicer
// Reusable UI over FishSlicer: point it at a transparent side-profile fish PNG,
// tweak the slice fractions, Preview the cut boundaries, then Build the rig.
public class FishSlicerWindow : EditorWindow
{
    FishSlicer.Config cfg = new FishSlicer.Config();
    Texture2D preview;
    string status = "Pick a transparent, side-profile fish PNG (faces right). Preview, tweak, then Build.";

    [MenuItem("Tools/Fish Tank/Fish Slicer")]
    static void Open() => GetWindow<FishSlicerWindow>("Fish Slicer").minSize = new Vector2(360, 560);

    void OnGUI()
    {
        EditorGUILayout.LabelField("Source", EditorStyles.boldLabel);
        cfg.species = EditorGUILayout.TextField("Species", cfg.species);
        var srcObj = AssetDatabase.LoadAssetAtPath<Texture2D>(cfg.srcPath);
        var picked = (Texture2D)EditorGUILayout.ObjectField("Source PNG", srcObj, typeof(Texture2D), false);
        if (picked != null) cfg.srcPath = AssetDatabase.GetAssetPath(picked);
        EditorGUILayout.LabelField("Path", cfg.srcPath);
        cfg.faceRight = EditorGUILayout.Toggle("Faces Right", cfg.faceRight);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Cut fractions", EditorStyles.boldLabel);
        cfg.tailFrac = EditorGUILayout.Slider("Tail (rear %)", cfg.tailFrac, 0.1f, 0.5f);
        EditorGUILayout.LabelField("Dorsal fin (upper)");
        cfg.dorsalX0 = EditorGUILayout.Slider("  x start", cfg.dorsalX0, 0f, 1f);
        cfg.dorsalX1 = EditorGUILayout.Slider("  x end", cfg.dorsalX1, 0f, 1f);
        cfg.dorsalY = EditorGUILayout.Slider("  base y", cfg.dorsalY, 0.3f, 0.9f);
        EditorGUILayout.LabelField("Pectoral / lower fin");
        cfg.pecX0 = EditorGUILayout.Slider("  x start", cfg.pecX0, 0f, 1f);
        cfg.pecX1 = EditorGUILayout.Slider("  x end", cfg.pecX1, 0f, 1f);
        cfg.pecY = EditorGUILayout.Slider("  base y", cfg.pecY, 0.1f, 0.7f);
        cfg.overlapPx = EditorGUILayout.IntSlider("Seam overlap (px)", cfg.overlapPx, 0, 20);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Import / prefab", EditorStyles.boldLabel);
        cfg.targetWorldLength = EditorGUILayout.Slider("World length (u)", cfg.targetWorldLength, 0.5f, 4f);
        cfg.pointFilter = EditorGUILayout.Toggle("Point filter (pixel art)", cfg.pointFilter);
        cfg.sortingLayer = EditorGUILayout.TextField("Sorting layer", cfg.sortingLayer);
        cfg.bodyOrder = EditorGUILayout.IntField("Body order", cfg.bodyOrder);

        EditorGUILayout.Space();
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Preview cuts", GUILayout.Height(30)))
            {
                status = FishSlicer.Preview(cfg);
                preview = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Fish/" + cfg.species + "/_cuts_preview.png");
            }
            if (GUILayout.Button("Build rig", GUILayout.Height(30)))
                status = FishSlicer.Build(cfg);
        }
        EditorGUILayout.HelpBox(status, MessageType.Info);

        if (preview != null)
        {
            float w = position.width - 20f;
            GUILayout.Label(preview, GUILayout.Width(w), GUILayout.Height(w * preview.height / preview.width));
            EditorGUILayout.LabelField("cyan = tail joint · magenta = dorsal rect · yellow = lower-fin rect", EditorStyles.miniLabel);
        }
    }
}
