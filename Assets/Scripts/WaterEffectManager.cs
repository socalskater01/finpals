using System.Collections.Generic;
using UnityEngine;

// The EFFECTS shop's back end: auras, lighting moods and backdrops (WaterEffect prefabs in the
// catalog). Ownership and what's switched on are saved (PlayerPrefs). Each KIND has one slot:
// one aura, one lighting mood and one backdrop can be on together; switching within a kind
// fades the old one out and the new one in.
// An effect dropped straight into the scene to test just shows (it isn't touched unless you
// switch that same effect on or off in the shop).
public class WaterEffectManager : MonoBehaviour
{
    public static WaterEffectManager Instance { get; private set; }

    public List<WaterEffect> catalog = new List<WaterEffect>();

    // pf_aura_active is the original key (auras); the other kinds got their own.
    static readonly string[] ACTIVE_KEYS = { "pf_aura_active", "pf_light_active", "pf_backdrop_active" };
    readonly Dictionary<string, WaterEffect> live = new Dictionary<string, WaterEffect>();
    readonly List<WaterEffect> fadingOut = new List<WaterEffect>();
    readonly string[] activeId = { "", "", "" };

    void Awake() { Instance = this; }

    void Start()
    {
        foreach (var w in FindObjectsByType<WaterEffect>(FindObjectsSortMode.None))
            if (!live.ContainsKey(w.id)) live[w.id] = w;               // adopt test instances

        for (int k = 0; k < ACTIVE_KEYS.Length; k++)
        {
            activeId[k] = PlayerPrefs.GetString(ACTIVE_KEYS[k], "");
            var item = Find(activeId[k]);
            if (item != null && (int)item.kind == k && Owned(item)) Spawn(item).blend = 1f;   // already on: no fade at load
            else activeId[k] = "";
        }
    }

    static string Key(ShopItem item, string what) => "pf_aura_" + item.id + "_" + what;
    public bool Owned(WaterEffect item) => item != null && PlayerPrefs.GetInt(Key(item, "owned"), 0) == 1;
    public bool IsOn(WaterEffect item) => item != null && item.id == activeId[(int)item.kind];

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

    public void Toggle(WaterEffect item) { if (item != null) { if (IsOn(item)) SetOff(item.kind); else SetOn(item); } }

    // Switch this effect on (replacing whatever of its kind was on).
    public void SetOn(WaterEffect item)
    {
        if (item == null || !Owned(item)) return;
        Switch((int)item.kind, item);
    }

    // Switch off whatever of this kind is on.
    public void SetOff(WaterEffect.Kind kind) => Switch((int)kind, null);

    void Switch(int k, WaterEffect item)
    {
        string next = item != null ? item.id : "";
        if (next == activeId[k]) return;
        if (activeId[k] != "" && live.TryGetValue(activeId[k], out var old) && old != null) { live.Remove(activeId[k]); fadingOut.Add(old); }
        activeId[k] = next;
        if (item != null)
        {
            var w = Spawn(item);
            fadingOut.Remove(w);
        }
        PlayerPrefs.SetString(ACTIVE_KEYS[k], activeId[k]);
        PlayerPrefs.Save();
    }

    // The effect of this kind that's on right now (the live instance), if any.
    public WaterEffect ActiveOf(WaterEffect.Kind kind) =>
        live.TryGetValue(activeId[(int)kind], out var w) ? w : null;

    void Update()
    {
        float dt = Time.deltaTime;
        foreach (var id in activeId)
            if (id != "" && live.TryGetValue(id, out var on) && on != null)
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
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var c in catalog) if (c != null && c.id == id) return c;
        return null;
    }

    [ContextMenu("Test: reset all effects (unowned, off)")]
    public void ResetAll()
    {
        foreach (var item in catalog) if (item != null) PlayerPrefs.DeleteKey(Key(item, "owned"));
        foreach (var k in ACTIVE_KEYS) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.Save();
    }
}
