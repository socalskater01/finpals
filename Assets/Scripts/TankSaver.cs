using UnityEngine;

// Keeps the tank saved: every few seconds, when the app is paused / sent to the background,
// and when it quits. (Lives on the TankManager in the Tank scene.)
public class TankSaver : MonoBehaviour
{
    public float saveEvery = 15f;
    float t;

    void Update()
    {
        t += Time.unscaledDeltaTime;
        if (t >= saveEvery) { t = 0f; FishProductionGrowth.PrepareSave();TankSave.Save(); }
    }

    void OnApplicationPause(bool paused) { if (paused) { FishProductionGrowth.PrepareSave();TankSave.Save(); } }
    void OnApplicationQuit() { FishProductionGrowth.PrepareSave();TankSave.Save(); }
}
