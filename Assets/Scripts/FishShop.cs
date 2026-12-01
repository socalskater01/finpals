using System.Linq;
using System.Collections.Generic;
using UnityEngine;

// Main shop uses curated adult/Fry offers. The legacy species catalog and discount
// overload remain available to Sheldon's existing juvenile deals.
public class FishShop : MonoBehaviour
{
    public static FishShop Instance { get; private set; }

    public List<FishSpecies> Catalog
    {
        get { var r = SpeciesRegistry.Get(); return r != null ? r.common : new List<FishSpecies>(); }
    }
    [Tooltip("Life stage a bought fish arrives at (0 fry, 1 juvenile, 2 adult).")]
    [Range(0, 2)] public int arriveStage = 1;

    readonly List<FishShopOffer> offers=new List<FishShopOffer>();int offerWeek=-1;
    public IReadOnlyList<FishShopOffer> Offers
    {
        get
        {
            if(offerWeek!=FishShopCatalog.CurrentWeek)
            {
                foreach(var offer in offers)if(offer!=null)Destroy(offer.gameObject);
                offers.Clear();offerWeek=FishShopCatalog.CurrentWeek;offers.AddRange(FishShopCatalog.Build(transform,offerWeek));
            }
            return offers;
        }
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetInstance(){Instance=null;}
    void Awake() { Instance = this; }
    void OnDestroy(){if(Instance==this)Instance=null;}
    public FishController BuyOffer(FishShopOffer offer)
    {
        if(offer==null||!Offers.Contains(offer)||offer.Species==null||!offer.Genes.IsValid||!FishShopCatalog.Available(offer)||Camera.main==null||!Wallet.CanAfford(offer.shellCost,offer.pearlCost))return null;
        // Instantiate before charging, then persist stock and the acquired fish together in the normal tank save.
        var fish=Spawn(offer.Species);if(fish==null)return null;
        fish.State.stage=offer.Stage;fish.State.growth=0;
        FishGeneticsComponent.Ensure(fish).Restore(offer.Genes);
        fish.GetComponent<ModularFishVisual>()?.Synchronize();
        if(!Wallet.TrySpend(offer.shellCost,offer.pearlCost)){Destroy(fish.gameObject);return null;}
        FishShopCatalog.Consume(offer);FishProductionGrowth.PrepareSave();TankSave.Save();
        FishCollectionService.Ensure().Observe(fish);
        AudioManager.Instance?.PlayFryBorn();return fish;
    }

    public int CountInTank(FishSpecies item)
    {
        if (item == null) return 0;
        int n = 0;
        foreach (var f in FishController.All) if (f != null && FishSpecies.IdOf(f) == item.id) n++;
        return n;
    }

    public bool Buy(FishSpecies item) => item != null && Buy(item, item.shellCost, item.pearlCost);

    // ...at a given price (Sheldon the merchant's deals).
    public bool Buy(FishSpecies item, int shells, int pearls)
    {
        if (item == null || !Wallet.TrySpend(shells, pearls)) return false;
        Spawn(item);
        AudioManager.Instance?.PlayFryBorn();          // a happy chime
        return true;
    }

    // One new fish swims in from the left or right edge of the tank.
    public FishController Spawn(FishSpecies item)
    {
        var cam = Camera.main;
        Vector2 lo = cam.ViewportToWorldPoint(Vector3.zero), hi = cam.ViewportToWorldPoint(Vector3.one);
        bool fromLeft = Random.value < 0.5f;
        float y = Random.Range(lo.y + 2.2f, hi.y - 1.5f);
        var start = new Vector2(fromLeft ? lo.x - 1.2f : hi.x + 1.2f, y);
        var go = Instantiate(item.gameObject, start, Quaternion.identity);
        FishIdentity.GetOrAdd(go.transform).InitializeNew(FishCreationSource.PurchasedFish);
        FishSpecies.NewLook(go, 0f);
        string n = PickName(item);
        go.name = "Fish (" + n + ")";
        var st = go.GetComponent<FishState>();
        if (st != null)
        {
            st.SetupInitial(n, Random.Range(2f, 8f), Random.Range(2f, 8f));
            st.stage = arriveStage;
        }
        var fc = go.GetComponent<FishController>();
        if (fc != null) fc.SwimPath(new[] { new Vector2(fromLeft ? lo.x + 2.2f : hi.x - 2.2f, y) }, 1f, null);   // swims in
        return fc;
    }

    static string PickName(FishSpecies item)
    {
        var used = new HashSet<string>();
        foreach (var f in FishController.All) if (f != null && f.State != null) used.Add(f.State.fishName);
        var pool = item.names != null && item.names.Length > 0 ? item.names : new[] { "finn" };
        for (int i = 0; i < 12; i++)
        {
            string n = pool[Random.Range(0, pool.Length)];
            if (!used.Contains(n)) return n;
        }
        string b = pool[Random.Range(0, pool.Length)];
        for (int k = 2; ; k++) if (!used.Contains(b + k)) return b + k;
    }
}
