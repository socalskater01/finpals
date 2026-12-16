using System.Collections.Generic;
using UnityEngine;

// The decoration shop's back end. Add decoration PREFABS (with a Decoration component) to the
// catalog in the Inspector and they appear in the Upgrades menu, in this order. Ownership,
// position and depth are saved (PlayerPrefs) and restored when the tank loads.
// A decoration already sitting in the scene (e.g. a prefab dropped in to test) is adopted as
// that item's instance rather than duplicated.
// Moving: hold a placed item for 3 s in the tank (TankManager) or drag it in placement mode
// (PlacementUI) — it follows your finger anywhere and floats down to the bottom when let go
// (floating toys stay where you let go; their height is saved as "lift").
public class DecorationManager : MonoBehaviour
{
    public static DecorationManager Instance { get; private set; }

    public List<Decoration> catalog = new List<Decoration>();

    public bool Placing => placing != null;
    public Decoration PlacingItem => placing;
    public System.Action<Decoration> OnPlacementStarted;
    public System.Action OnPlacementEnded;

    readonly Dictionary<string, Decoration> live = new Dictionary<string, Decoration>();
    Decoration placing;

    void Awake()
    {
        Instance = this;
        // OLIVE's plants & toys and the seasonal decor live in Resources/CareItems (no scene setup needed)
        foreach (var d in Resources.LoadAll<Decoration>("CareItems"))
            if (d != null && !catalog.Exists(c => c != null && c.id == d.id)) catalog.Add(d);
    }

    void Start()
    {
        foreach (var d in FindObjectsByType<Decoration>(FindObjectsSortMode.None))
            if (!live.ContainsKey(d.id)) live[d.id] = d;          // adopt test instances in the scene

        foreach (var item in catalog)
        {
            if (item == null || !Owned(item) || !Placed(item)) continue;
            var d = Instance_(item);
            d.SetRow(SavedRow(item));
            d.SetLift(PlayerPrefs.GetFloat(Key(item, "lift"), 0f));   // floating toys: their height in the water
            d.SetX(PlayerPrefs.GetFloat(Key(item, "x"), 0f));
            d.SetRotation(PlayerPrefs.GetInt(Key(item, "rot"), item.startStep));
        }
        StartCoroutine(GiveGifts());
        StartCoroutine(Unstack());
    }

    // ONE-TIME FIX: decorations bought before the drop-where-you're-looking change all landed on the
    // same spot and piled up. Spread any that sit on top of another onto clear sand close by.
    System.Collections.IEnumerator Unstack()
    {
        const string KEY = "pf_deco_unstack_v1";
        if (PlayerPrefs.GetInt(KEY, 0) == 1) yield break;
        yield return null; yield return null;                       // everything's down (and the gifts)
        var placed = new List<Decoration>();
        foreach (var kv in live)
        {
            var item = CatalogEntry(kv.Value);
            if (kv.Value != null && item != null && Owned(item) && Placed(item)) placed.Add(kv.Value);
        }
        placed.Sort((a, b) => b.halfWidth.CompareTo(a.halfWidth));   // big ones stay put, small ones move
        int moved = 0;
        for (int i = 1; i < placed.Count; i++)
        {
            var d = placed[i];
            bool piled = false;
            for (int j = 0; j < i && !piled; j++)
            {
                var o = placed[j];
                float overlap = Mathf.Min(d.HomeX + d.halfWidth, o.HomeX + o.halfWidth) - Mathf.Max(d.HomeX - d.halfWidth, o.HomeX - o.halfWidth);
                piled = overlap > Mathf.Min(d.halfWidth, o.halfWidth) * 1.2f;     // mostly covering each other
            }
            if (!piled) continue;
            var item = CatalogEntry(d);
            d.SetX(FreeX(d, d.HomeX - 6f, d.HomeX + 6f, d.HomeX));
            PlayerPrefs.SetFloat(Key(item, "x"), d.HomeX);
            moved++;
        }
        PlayerPrefs.SetInt(KEY, 1);
        PlayerPrefs.Save();
        if (moved > 0) Debug.Log("[Decorations] spread out " + moved + " piled-up decorations");
    }

    // Free gifts (Decoration.freeGift - the satchel's treasure chest): once, a frame in so the plants,
    // props and critters are all down, onto a clear patch of sand on the reef side (right half).
    System.Collections.IEnumerator GiveGifts()
    {
        yield return null;
        foreach (var item in catalog)
        {
            if (item == null || !item.freeGift || Owned(item) || PlayerPrefs.GetInt(Key(item, "gifted"), 0) == 1) continue;
            float minX = TankSpace.Wide ? TankSpace.Left + TankSpace.ScreenWidth : float.NegativeInfinity;
            float x = ClearSand.Pick(item.floorY, item.halfWidth, item.halfHeight * 2f, 0f, null, minX);
            PlayerPrefs.SetInt(Key(item, "gifted"), 1);
            PlayerPrefs.SetInt(Key(item, "owned"), 1);
            PlayerPrefs.SetInt(Key(item, "placed"), 1);
            PlayerPrefs.SetInt(Key(item, "row"), (int)item.startRow);
            PlayerPrefs.SetInt(Key(item, "rot"), item.startStep);
            var d = Instance_(item);
            d.SetRow(item.startRow);
            d.SetRotation(item.startStep);
            d.SetX(x);
            PlayerPrefs.SetFloat(Key(item, "x"), d.HomeX);
            PlayerPrefs.Save();
        }
    }

    // A present (an expedition SOUVENIR): owned and set down on clear sand, near where you're looking.
    public void Gift(Decoration item)
    {
        if (item == null || Owned(item)) return;
        float x = ClearSand.Pick(item.floorY, item.halfWidth, item.halfHeight * 2f);
        PlayerPrefs.SetInt(Key(item, "owned"), 1);
        PlayerPrefs.SetInt(Key(item, "placed"), 1);
        PlayerPrefs.SetInt(Key(item, "row"), (int)item.startRow);
        PlayerPrefs.SetInt(Key(item, "rot"), item.startStep);
        var d = Instance_(item);
        d.SetRow(item.startRow);
        d.SetRotation(item.startStep);
        d.SetX(x);
        PlayerPrefs.SetFloat(Key(item, "x"), d.HomeX);
        PlayerPrefs.Save();
    }

    static string Key(Decoration item, string what) => "pf_deco_" + item.id + "_" + what;
    public bool Owned(Decoration item) => item != null && PlayerPrefs.GetInt(Key(item, "owned"), 0) == 1;
    public bool Placed(Decoration item) => item != null && PlayerPrefs.GetInt(Key(item, "placed"), 0) == 1;

    // Pay for it (both currencies at once) and go straight to placing it.
    public bool Buy(Decoration item) => item != null && Buy(item, item.shellCost, item.pearlCost);

    // ...at a given price (Sheldon the merchant's deals).
    public bool Buy(Decoration item, int shells, int pearls)
    {
        if (item == null || Owned(item)) return false;
        if (!Wallet.TrySpend(shells, pearls)) return false;
        PlayerPrefs.SetInt(Key(item, "owned"), 1);
        PlayerPrefs.Save();
        AudioManager.Instance?.PlayFryBorn();          // a happy chime
        BeginPlacement(item);
        return true;
    }

    // Start dragging an owned item around (a catalog prefab or an instance in the tank).
    public void BeginPlacement(Decoration itemOrInstance)
    {
        var item = CatalogEntry(itemOrInstance);
        if (item == null || !Owned(item)) return;
        var d = Instance_(item);
        if (!Placed(item))
        {
            d.SetRow(item.startRow);
            d.SetRotation(item.startStep);
            // drops onto clear sand in the part of the tank you're looking at (not always the same spot,
            // where bought things used to pile up on top of each other)
            var v = TankSpace.View;
            d.SetX(FreeX(d, v.xMin + 0.4f + d.halfWidth, v.xMax - 0.4f - d.halfWidth, v.center.x));
        }
        placing = d;
        OnPlacementStarted?.Invoke(d);
    }

    public void SetPlacingRow(Decoration.Row row) { if (placing != null) placing.SetRow(row); }

    // the saved row (older saves only knew in front of / behind the seagrass)
    Decoration.Row SavedRow(Decoration item)
    {
        if (PlayerPrefs.HasKey(Key(item, "row"))) return (Decoration.Row)Mathf.Clamp(PlayerPrefs.GetInt(Key(item, "row")), 0, 2);
        if (PlayerPrefs.HasKey(Key(item, "front"))) return PlayerPrefs.GetInt(Key(item, "front")) == 1 ? Decoration.Row.Front : Decoration.Row.Middle;
        return item.startRow;
    }
    public void RotatePlacing(int dir) { if (placing != null) placing.Rotate(dir); }

    // ---- pick it up and carry it anywhere; let go and it floats down to the bottom ----
    Decoration carrying;
    Vector2 carryPos;
    public bool Carrying => carrying != null;

    public void PickUp(Decoration d)
    {
        if (d == null) return;
        carrying = d;
        carryPos = d.transform.position;
        d.Carry(carryPos);
    }

    public void CarryBy(Vector2 worldDelta)
    {
        if (carrying != null) carryPos = carrying.Carry(carryPos + worldDelta);
    }

    public void Drop()
    {
        if (carrying == null) return;
        var d = carrying;
        carrying = null;
        d.Drop();
        var item = CatalogEntry(d);
        if (item != null && Placed(item) && d != placing)          // moved in the tank: remember the spot
        {
            PlayerPrefs.SetFloat(Key(item, "x"), d.HomeX);
            if (d.floats) PlayerPrefs.SetFloat(Key(item, "lift"), d.Lift);
            PlayerPrefs.Save();
            DailyTasks.Report("prop");
        }
    }

    public void FinishPlacement()
    {
        if (placing == null) return;
        if (carrying == placing) Drop();
        var item = CatalogEntry(placing);
        PlayerPrefs.SetInt(Key(item, "placed"), 1);
        PlayerPrefs.SetFloat(Key(item, "x"), placing.HomeX);
        PlayerPrefs.SetInt(Key(item, "row"), (int)placing.CurrentRow);
        PlayerPrefs.SetInt(Key(item, "rot"), placing.RotationStep);
        if (placing.floats) PlayerPrefs.SetFloat(Key(item, "lift"), placing.Lift);
        PlayerPrefs.Save();
        placing = null;
        DailyTasks.Report("prop");
        OnPlacementEnded?.Invoke();
    }

    // A placed, owned decoration under this world point (tap it to move it again).
    // A spot on the sand between lo and hi where d doesn't cover another decoration (judged by where
    // each one is SETTLING - HomeX - not where it's drawn, since moved ones are still floating over).
    // Of the free spots, the one nearest 'prefer'; if nothing is free, the least covered.
    float FreeX(Decoration d, float lo, float hi, float prefer)
    {
        lo = Mathf.Max(lo, TankSpace.Left + 0.6f + d.halfWidth);
        hi = Mathf.Min(hi, TankSpace.Right - 0.6f - d.halfWidth);
        if (lo > hi) return Mathf.Clamp(prefer, TankSpace.Left + 0.6f + d.halfWidth, TankSpace.Right - 0.6f - d.halfWidth);
        float best = Mathf.Clamp(prefer, lo, hi), bestScore = float.MaxValue;
        for (int i = 0; i <= 120; i++)
        {
            float x = Mathf.Lerp(lo, hi, i / 120f);
            float cover = 0f;
            foreach (var kv in live)
            {
                var o = kv.Value;
                if (o == null || o == d || o.floats || !Placed(CatalogEntry(o) ?? o)) continue;
                float w = Mathf.Min(x + d.halfWidth, o.HomeX + o.halfWidth) - Mathf.Max(x - d.halfWidth, o.HomeX - o.halfWidth);
                if (w > 0f) cover += w;
            }
            float score = cover * 100f + Mathf.Abs(x - prefer) + Random.value * 0.3f;
            if (score < bestScore) { bestScore = score; best = x; }
        }
        return best;
    }

    // When several overlap, the one on top wins: front row first, then the smaller one (a little prop
    // sitting in front of a big one), then whichever centre is closest to your finger.
    public Decoration PlacedAt(Vector2 world)
    {
        Decoration best = null; float bestScore = float.MaxValue;
        foreach (var kv in live)
        {
            var d = kv.Value;
            var item = CatalogEntry(d);
            if (d == null || item == null || !Owned(item) || !d.Contains(world)) continue;
            float score = (int)d.CurrentRow * 100f + d.halfWidth * d.halfHeight * 4f + Vector2.Distance(world, d.transform.position);
            if (score < bestScore) { bestScore = score; best = d; }
        }
        return best;
    }

    Decoration CatalogEntry(Decoration d)
    {
        if (d == null) return null;
        foreach (var c in catalog) if (c != null && c.id == d.id) return c;
        return null;
    }

    Decoration Instance_(Decoration item)
    {
        if (live.TryGetValue(item.id, out var d) && d != null) return d;
        d = Instantiate(item);
        d.name = item.name;
        live[item.id] = d;
        return d;
    }

    [ContextMenu("Test: reset all decorations (unowned)")]
    public void ResetAll()
    {
        foreach (var item in catalog)
        {
            if (item == null) continue;
            foreach (var w in new[] { "owned", "placed", "x", "front", "row", "rot", "lift", "gifted" }) PlayerPrefs.DeleteKey(Key(item, w));
        }
        PlayerPrefs.Save();
    }
}
