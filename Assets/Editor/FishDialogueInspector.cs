using UnityEditor;
using UnityEngine;

public sealed class FishDialogueInspector : EditorWindow
{
    [MenuItem("Tools/Tiny Tides/Fish Dialogue Inspector")]
    public static void Open() { GetWindow<FishDialogueInspector>("Fish dialogue"); }
    void OnInspectorUpdate() { Repaint(); }
    void OnGUI()
    {
        EditorGUILayout.LabelField("Local dialogue — read only", EditorStyles.boldLabel);
        var fish = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<FishIdentity>() : null;
        if (fish == null) { EditorGUILayout.HelpBox("Select a persistent fish during Play mode.", MessageType.Info); return; }
        foreach (var director in Object.FindObjectsByType<FishDialogueDirector>(FindObjectsSortMode.None))
            if (director.gameObject.scene == fish.gameObject.scene) EditorGUILayout.HelpBox(director.DebugFor(fish.Id), MessageType.None);
    }
}
