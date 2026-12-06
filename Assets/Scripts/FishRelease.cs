using UnityEngine;

// RELEASE A FISH (Fish Details -> RELEASE TO THE SEA): the fish swims up out of the tank and
// home to the sea, and the sea sends a thank-you gift. Older, higher-level and rarer fish send
// bigger gifts (rare fish also send pearls). It frees a space in the tank for new fry.
// You always keep at least `KeepAtLeast` fish.
public static class FishRelease
{
    public const int KeepAtLeast = 2;

    public static bool CanRelease(FishState fish, out string why)
    {
        why = null;
        var f = fish != null ? fish.GetComponent<FishController>() : null;
        int count = 0;
        foreach (var other in FishController.All) if (other != null) count++;
        if (f == null) why = "THIS FISH CAN'T BE RELEASED.";
        else if (count <= KeepAtLeast) why = "KEEP AT LEAST " + KeepAtLeast + " FISH IN YOUR TANK.";
        else if (f.IsCourting) why = "THIS FISH IS BUSY DANCING. TRY AGAIN SOON.";
        else if (f.GetComponent<FishReleaseSwim>() != null) why = "ALREADY ON ITS WAY HOME.";
        return why == null;
    }

    public static EconomyDialog.Reward Gift(FishState fish)
    {
        var f = fish.GetComponent<FishController>();
        var genes = fish.GetComponent<FishGeneticsComponent>()?.Export();
        var rarity = genes != null && genes.IsValid ? genes.rarity : FishRarity.Normal;
        int level = FishLevels.Level(f);
        float shells = (15 + 15 * Mathf.Clamp(fish.stage, 0, 3) + 6 * (level - 1)) * TidePot.RarityBonus(rarity);
        int pearls = rarity == FishRarity.Rare || rarity == FishRarity.UltraRare ? 1 : rarity == FishRarity.Special ? 2 : 0;
        return new EconomyDialog.Reward(Mathf.RoundToInt(shells / 5f) * 5, pearls);
    }

    public static void Ask(FishState fish, System.Action released)
    {
        if (fish == null) return;
        string name = FishDetailsUI.DisplayName(fish.fishName).ToUpperInvariant();
        if (!CanRelease(fish, out var why)) { EconomyDialog.Show("RELEASE " + name, why, null, "OK", null, primaryGold: false); return; }
        EconomyDialog.Show("RELEASE " + name + "?",
            name + " WILL SWIM HOME TO THE SEA. THIS CAN'T BE UNDONE. THE SEA SENDS A THANK-YOU GIFT:",
            Gift(fish), "RELEASE", () => { if (Release(fish)) released?.Invoke(); }, "KEEP", null);
    }

    public static bool Release(FishState fish)
    {
        if (!CanRelease(fish, out _)) return false;
        var f = fish.GetComponent<FishController>();
        var gift = Gift(fish);
        string name = FishDetailsUI.DisplayName(fish.fishName).ToUpperInvariant();
        f.gameObject.AddComponent<FishReleaseSwim>();
        Vector2 at = (Vector2)f.transform.position + Vector2.up * 0.6f;
        Rewards.Shells(gift.shells, at);
        if (gift.pearls > 0) Rewards.Pearls(gift.pearls, at + Vector2.up * 0.35f);
        AudioManager.Instance?.PlaySparkle();
        if (name.Length > 12) name = name.Substring(0, 12);
        TaskToast.Show(name + " SWAM HOME. THANK YOU!", gift.pearls > 0 ? "pearl" : "shell", gift.pearls > 0 ? gift.pearls : gift.shells);
        return true;
    }
}

// Swims the released fish up through the surface, fades it out, then removes it and saves.
public class FishReleaseSwim : MonoBehaviour
{
    FishController fish;
    SpriteRenderer[] renderers;
    float t;

    void Start()
    {
        fish = GetComponent<FishController>();
        renderers = GetComponentsInChildren<SpriteRenderer>();
        var v = EconomyHub.View;
        Vector2 p = transform.position;
        fish.SwimPath(new[] { new Vector2(p.x, Mathf.Min(v.yMax - 0.8f, p.y + 1.5f)), new Vector2(p.x + 0.6f, v.yMax + 1.5f) }, 1.4f, null);
        FishLevels.Forget(fish);
    }

    void Update()
    {
        t += Time.deltaTime;
        // fade over the last part (and in any case after 4 s, in case the path stops early)
        float a = Mathf.Clamp01((4f - t) / 1.2f);
        if (transform.position.y > EconomyHub.View.yMax - 0.4f) a = Mathf.Min(a, 0f);
        foreach (var r in renderers) if (r != null) { var c = r.color; c.a = Mathf.Min(c.a, a); r.color = c; }
        if (a <= 0f)
        {
            gameObject.SetActive(false);          // leaves FishController.All before the save
            TankSave.Save();
            Destroy(gameObject);
        }
    }
}
