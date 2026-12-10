using UnityEngine;

// A phone notification when SHELDON (the hermit crab) or OLIVE (the octopus) turns up while the app
// is closed or in the background. When you leave the app we schedule one notification for each
// merchant's next visit (MerchantVisits / OliveVisits keep the real-time clock); when you come back
// they're all cleared, because then you'll see the merchant in the tank anyway.
// We ask iOS for permission the first time a merchant visits, so the question makes sense when it pops up.
// Added by EconomyHub (tank only). Key: pf_notif_asked.
public class MerchantNotifications : MonoBehaviour
{
    const string K_ASKED = "pf_notif_asked";
    const string ID_SHELDON = "merchant_sheldon", ID_OLIVE = "merchant_olive";
    float checkT;

    void Start() { ClearAll(); }

    void Update()
    {
        checkT -= Time.unscaledDeltaTime;
        if (checkT > 0f) return;
        checkT = 1f;
        if (PlayerPrefs.GetInt(K_ASKED, 0) == 1) return;
        if (HermitMerchant.Active == null && OliveMerchant.Active == null) return;
        PlayerPrefs.SetInt(K_ASKED, 1); PlayerPrefs.Save();
        Ask();
    }

    void OnApplicationPause(bool paused) { if (paused) ScheduleAll(); else ClearAll(); }
    void OnApplicationQuit() { ScheduleAll(); }

    void ScheduleAll()
    {
        ClearAll();
        var now = System.DateTime.UtcNow;
        var mv = MerchantVisits.Instance;
        if (mv != null && mv.Loaded)
            Schedule(ID_SHELDON, mv.NextUtc - now, "SHELDON IS HERE!",
                "The hermit crab merchant just set up shop in your tank. He's only staying a few minutes!");
        var ov = OliveVisits.Instance;
        if (ov != null && ov.Loaded)
            Schedule(ID_OLIVE, ov.NextUtc - now, "OLIVE IS VISITING!",
                "Olive the shopkeeper swam in with fish food, plants and toys. Come say hi before she leaves!");
        for (int i = 0; i < Dives.Active.Count && i < Dives.MAX_SLOTS; i++)
        {
            var d = Dives.Active[i];
            string n = FishDetailsUI.DisplayName(d.fish != null ? d.fish.name : "Your fish");
            Schedule("dive_" + i, System.DateTimeOffset.FromUnixTimeSeconds(d.end).UtcDateTime - now, n + " is home from an expedition!",
                n + " swam back from " + Dives.The(d.zone).ToLowerInvariant() + ". Come see what it found!");
        }
    }

#if UNITY_IOS && !UNITY_EDITOR
    // native bridge: Assets/Plugins/iOS/FinpalsNotifications.mm
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void _FinpalsNotifAsk();
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void _FinpalsNotifSchedule(string id, string title, string body, double seconds);
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void _FinpalsNotifClear(string id);

    void Ask() { _FinpalsNotifAsk(); }

    static void Schedule(string id, System.TimeSpan wait, string title, string body)
    {
        if (wait.TotalSeconds < 15) return;                // they'll be there when you open the app anyway
        _FinpalsNotifSchedule(id, title, body, wait.TotalSeconds);
    }

    static void ClearAll()
    {
        _FinpalsNotifClear(ID_SHELDON); _FinpalsNotifClear(ID_OLIVE);
        for (int i = 0; i < Dives.MAX_SLOTS; i++) _FinpalsNotifClear("dive_" + i);
    }
#else
    void Ask() { }
    static void Schedule(string id, System.TimeSpan wait, string title, string body) { }
    static void ClearAll() { }
#endif
}
