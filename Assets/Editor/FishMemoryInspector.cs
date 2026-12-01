using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(FishIdentity))]
public sealed class FishIdentityInspector : Editor
{
    public override void OnInspectorGUI()
    {
        var identity = (FishIdentity)target;
        EditorGUILayout.LabelField(identity.IsPreview ? "Preview (not persistent)" : "Individual identity", EditorStyles.boldLabel);
        EditorGUILayout.SelectableLabel(identity.Id ?? "Not initialized", GUILayout.Height(18));
        EditorGUILayout.LabelField("Created (Unix milliseconds)", identity.CreatedAtUnixMs.ToString());
        EditorGUILayout.LabelField("Source", identity.CreationSource.ToString());
        EditorGUILayout.LabelField("Mother", identity.MotherId ?? "None");
        EditorGUILayout.LabelField("Father", identity.FatherId ?? "None");
    }
}

[CustomEditor(typeof(FishMemoryComponent))]
public sealed class FishMemoryInspector : Editor
{
    public override void OnInspectorGUI()
    {
        var component = (FishMemoryComponent)target;
        EditorGUILayout.SelectableLabel(component.OwnerId ?? "Preview / not initialized", GUILayout.Height(18));
        if (component.Memories == null) return;
        var store = component.Memories;
        store.SetCapacity(EditorGUILayout.IntSlider("Memory capacity", store.Capacity, 1, FishMemoryRules.HardCapacity));
        EditorGUILayout.LabelField("Memory count", store.Count.ToString());
        Draw("Most recent", store.GetRecentMemories(5));
        Draw("Highest importance", store.GetImportantMemories(5));
        var relationships = component.Relationships;
        relationships.SetCapacity(EditorGUILayout.IntSlider("Relationship capacity", relationships.Capacity, 1, FishMemoryRules.HardCapacity));
        EditorGUILayout.LabelField("Relationships", relationships.Count.ToString());
        foreach (var r in relationships.Export())
        {
            EditorGUILayout.SelectableLabel(r.otherFishId, GUILayout.Height(18));
            EditorGUILayout.LabelField($"Familiarity {r.familiarity:0.##}   Affinity {r.affinity:0.##}   Rivalry {r.rivalry:0.##}");
            EditorGUILayout.LabelField($"{r.kind} · interactions {r.interactions} · last {r.lastInteractionTimestamp}");
        }
    }

    static void Draw(string label, System.Collections.Generic.IReadOnlyList<FishMemory> memories)
    {
        EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
        foreach (var m in memories)
            EditorGUILayout.LabelField($"{m.type} · {m.valence} · importance {m.importance} · {m.timestampUnixMs}",
                $"ID {m.memoryId} / related {m.relatedFishId}, {m.secondRelatedFishId}");
    }
}
