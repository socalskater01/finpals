using UnityEditor;
using Finpals.NeuralShadow;

public static class NeuralPilotMenu
{
    [MenuItem("Tools/Tiny Tides/Neural Pilot/Enable Limited Pilot")]
    static void Enable() { if(EditorApplication.isPlaying)NeuralLivePilot.Enabled=true; }
    [MenuItem("Tools/Tiny Tides/Neural Pilot/KILL SWITCH - Disable Immediately")]
    static void Kill() { NeuralLivePilot.Enabled=false; }
}
