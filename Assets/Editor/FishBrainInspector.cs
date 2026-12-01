using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(FishBrainAgent))]
public sealed class FishBrainInspector : Editor
{
    public override void OnInspectorGUI()
    {
        var agent = (FishBrainAgent)target;
        serializedObject.Update();
        EditorGUI.BeginChangeCheck();
        var implementation = (FishBrainImplementation)EditorGUILayout.EnumPopup("Shadow implementation", agent.Implementation);
        var mode = (FishBrainMode)EditorGUILayout.EnumPopup("Brain mode", agent.Mode);
        var interval = EditorGUILayout.Slider("Decision interval (seconds)", agent.DecisionInterval, 1, 4);
        if (implementation == FishBrainImplementation.Utility) EditorGUILayout.PropertyField(serializedObject.FindProperty("utilitySettings"), true);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(agent, "Configure fish brain");
            serializedObject.ApplyModifiedProperties();
            agent.Implementation = implementation;
            agent.Mode = mode; agent.DecisionInterval = interval;
            agent.RefreshSelectedBrain();
            EditorUtility.SetDirty(agent);
            if (PrefabUtility.IsPartOfPrefabInstance(agent)) PrefabUtility.RecordPrefabInstancePropertyModifications(agent);
        }
        EditorGUILayout.HelpBox(agent.Mode == FishBrainMode.Live ? "Live execution is not implemented. This mode only observes and proposes, just like Shadow." : "FishController remains authoritative. Proposals never execute.", MessageType.Info);
        EditorGUILayout.LabelField("Implementation", agent.BrainName);
        EditorGUILayout.LabelField("Capabilities", agent.Capabilities.ToString());
        EditorGUILayout.LabelField("Last decision (Unix ms)", agent.LastDecisionTimestampUnixMs.ToString());
        EditorGUILayout.LabelField("Totals", $"{agent.TotalProposals} accepted / {agent.RejectedProposals} rejected");
        EditorGUILayout.LabelField("Evaluations", agent.Telemetry.Evaluations.ToString());
        EditorGUILayout.LabelField("Last rejection", agent.LastRejection.ToString());
        foreach (FishActionType action in System.Enum.GetValues(typeof(FishActionType)))
            EditorGUILayout.LabelField("Proposed " + action, agent.Telemetry.Count(action).ToString());
        EditorGUILayout.LabelField("Comparisons", $"{agent.ComparableProposals} comparable / {agent.MatchingProposals} match / {agent.DifferentProposals} differ / {agent.UnknownComparisons} unknown");
        var o = agent.LastObservation;
        if (o != null)
        {
            EditorGUILayout.SelectableLabel(o.FishId, GUILayout.Height(18));
            EditorGUILayout.LabelField("Species", o.Species);
            EditorGUILayout.LabelField("Needs", $"Hunger {o.Hunger:0.##} / Energy {o.Energy:0.##} / Stress {o.Stress:0.##}");
            EditorGUILayout.LabelField("Existing / last action", $"{FishBehaviorComparison.Classify(o)} / {o.LastAction}");
        }
        var c = agent.LastContext;
        if (c != null)
        {
            EditorGUILayout.LabelField("Action lock", $"{c.ActionLock} / interruptible {c.IsInterruptible}");
            EditorGUILayout.LabelField("Action owner", c.Restrictions.Owner.ToString());
            EditorGUILayout.LabelField("Memory context count", c.ImportantMemories.Count.ToString());
            var r = c.NearbyRelationship;
            EditorGUILayout.LabelField("Nearby relationship", r == null ? "None" : $"{r.otherFishId}: familiarity {r.familiarity}, affinity {r.affinity}, rivalry {r.rivalry}");
        }
        var p = agent.LatestProposal;
        if (p != null)
        {
            EditorGUILayout.LabelField("Proposal", $"{p.Action} / urgency {p.Urgency:0.##} / confidence {p.Confidence:0.##}");
            EditorGUILayout.LabelField("Target", $"{p.TargetType} / {p.TargetFishId} / {p.TargetPosition}");
            EditorGUILayout.LabelField("Reason / comparison", $"{p.Reason} / {agent.LastComparison}");
            EditorGUILayout.LabelField("Sequence", p.Sequence.ToString());
        }
        if (!string.IsNullOrEmpty(agent.LastError)) EditorGUILayout.HelpBox(agent.LastError, MessageType.Warning);
        var utility = agent.UtilityDebug;
        if (utility != null)
        {
            EditorGUILayout.LabelField("Teacher margin / quality", $"{utility.Margin:0.000} / {utility.Quality}; eligible actions {utility.EligibleActionCount}");
            EditorGUILayout.LabelField("Utility winner", utility.Winner == null ? "None" : $"{utility.Winner.Action}: {utility.Winner.Score:0.000}");
            EditorGUILayout.LabelField("Runner-up", utility.RunnerUp == null ? "None" : $"{utility.RunnerUp.Action}: {utility.RunnerUp.Score:0.000}");
            foreach (var candidate in utility.Candidates)
            {
                EditorGUILayout.LabelField(candidate.Action.ToString(), candidate.Eligible ? candidate.Score.ToString("0.000") : "Excluded: " + candidate.Exclusion);
                foreach (var term in candidate.Contributions)
                    EditorGUILayout.LabelField("  " + term.Factor, $"{term.Amount:+0.000;-0.000;0.000} (source {term.SourceValue:0.###})");
            }
            foreach (var memory in utility.MemoryEffects)
                EditorGUILayout.LabelField("Memory " + memory.MemoryId, $"{memory.Relevance}; age {memory.AgeSeconds:0.#}s; importance {memory.Importance:0.##}; decay {memory.Decay:0.###}; signed {memory.SignedInfluence:0.###}");
        }
        if (Application.isPlaying && GUILayout.Button("Evaluate once (observation only)")) agent.EvaluateNow();
    }
}
