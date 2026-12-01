using System.Collections.Generic;
using UnityEngine;

// The AURAS shop's back end (water-effect upgrades). Add aura PREFABS (with a WaterEffect on the
// root) to the catalog in the Inspector and they appear under AURAS in the Upgrades menu.
// Ownership and which aura is switched on are saved (PlayerPrefs). One aura at a time: switching
// fades the old one out and the new one in.
// An aura dropped straight into the scene to test just shows (it isn't touched unless you
// switch that same aura on or off in the shop).
public class WaterEffectManager : MonoBehaviour
{
    public static WaterEffectManager Instance { get; private set; }

    public List<WaterEffect> catalog = new List<WaterEffect>();

    const string ACTIVE_KEY = "pf_aura_active";
    readonly Dictionary<string, WaterEffect> live = new Dictionary<string, WaterEffect>();
    readonly List<WaterEffect> fadingOut = new List<WaterEffect>();
    string activeId = "";

    void Awake() { Instance = this; }

    void Start()
    {
        foreach (var w in FindObjectsByType<WaterEffect>(FindObjectsSortMode.None))
            if (!live.ContainsKey(w.id)) live[w.id] = w;               // adopt test instances

        activeId = PlayerPrefs.GetString(ACTIVE_KEY, "");
        var item = Find(activeId);
        if (item != null && Owned(item)) Spawn(item).blend = 1f;       // already on: no fade at load
        else activeId = "";
    }

    static string Key(ShopItem item, string what) => "pf_aura_" + item.id + "_" + what;
    public bool Owned(WaterEffect item) => item != null && PlayerPrefs.GetInt(Key(item, "owned"), 0) == 1;
    public bool IsOn(WaterEffect item) => item != null && item.id == activeId;

    // Pay for it and switch it straight on.
    public bool Buy(WaterEffect item) => item != null && Buy(item, item.shellCost, item.pearlCost);

    // ...at a given price (Sheldon the merchant's deals).
    public bool Buy(WaterEffect item, int shells, int pearls)
    {
        if (item == null || Owned(item)) return false;
        if (!Wallet.TrySpend(shells, pearls)) return false;
        PlayerPrefs.SetInt(Key(item, "owned"), 1);
        PlayerPrefs.Save();
        AudioManager.Instance?.PlayFryBorn();          // a happy chime
        SetOn(item);
        return true;
    }

    public void Toggle(WaterEffect item) => SetOn(IsOn(item) ? null : item);

    // Switch to this aura (null = none).
    public void SetOn(WaterEffect item)
    {
        if (item != null && !Owned(item)) return;
        string next = item != null ? item.id : "";
        if (next == activeId) return;
        if (live.TryGetValue(activeId, out var old) && old != null) { live.Remove(activeId); fadingOut.Add(old); }
        activeId = next;
        if (item != null)
        {
            var w = Spawn(item);
            fadingOut.Remove(w);
        }
        PlayerPrefs.SetString(ACTIVE_KEY, activeId);
        PlayerPrefs.Save();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (live.TryGetValue(activeId, out var on) && on != null)
            on.blend = Mathf.MoveTowards(on.blend, 1f, dt / on.fadeSeconds);
        for (int i = fadingOut.Count - 1; i >= 0; i--)
        {
            var w = fadingOut[i];
            if (w == null) { fadingOut.RemoveAt(i); continue; }
            w.blend = Mathf.MoveTowards(w.blend, 0f, dt / w.fadeSeconds);
            if (w.blend <= 0f) { fadingOut.RemoveAt(i); Destroy(w.gameObject); }
        }
    }

    WaterEffect Spawn(WaterEffect item)
    {
        if (live.TryGetValue(item.id, out var w) && w != null) return w;
        w = Instantiate(item);
        w.name = item.name;
        w.blend = 0f;
        live[item.id] = w;
        return w;
    }

    WaterEffect Find(string id)
    {
        foreach (var c in catalog) if (c != null && c.id == id) return c;
        return null;
    }

    [ContextMenu("Test: reset all auras (unowned, off)")]
    public void ResetAll()
    {
        foreach (var item in catalog) if (item != null) PlayerPrefs.DeleteKey(Key(item, "owned"));
        PlayerPrefs.DeleteKey(ACTIVE_KEY);
        PlayerPrefs.Save();
    }
}
