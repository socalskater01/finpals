using UnityEngine;

// ONE SPECIAL THING AT A TIME. The golden fish, jellyfish blooms, golden bubbles, sand treasure
// and the message in a bottle all ask here before they start: if one of them (or Sheldon) is
// already in the tank (or Olive the shopkeeper), or one only just finished, they wait and try again a little later.
// The quiet gap is longer with CALM TANK on (Settings).
public static class TankEvents
{
    public const float NormalGap = 50f, CalmGap = 150f;
    public static float QuietGap => GameSettings.CalmTank ? CalmGap : NormalGap;

    static float lastBusy = -999f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { lastBusy = -999f; }

    public static bool AnyActive =>
        GoldenVisitor.Active.Count > 0 || Jellyfish.Active.Count > 0 || HermitMerchant.Active != null || OliveMerchant.Active != null ||
        GoldenBubbles.Busy || SandTreasure.Busy || BottleQuests.OnSand || SeaTurtleVisits.Busy || OrcaVisitor.Passing || WildGuests.Busy;

    // Called every frame (EconomyHub) so the quiet gap counts from when the last event ENDED.
    public static void Tick() { if (AnyActive) lastBusy = Time.time; }

    // True when nothing special is going on and the tank has been quiet long enough.
    public static bool CanStart
    {
        get
        {
            GameSettings.EnsureLoaded();
            if (AnyActive) { lastBusy = Time.time; return false; }
            return Time.time - lastBusy >= QuietGap;
        }
    }

    // Mark an event as begun (covers the moment before its first piece appears).
    public static void Started() { lastBusy = Time.time; }

    // How long a spawner waits before asking again after being told "not now".
    public static float Retry => Random.Range(6f, 14f);
}
