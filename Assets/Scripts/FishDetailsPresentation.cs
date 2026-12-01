using System.Globalization;
using UnityEngine;

public enum FishDetailStat { Hunger, Energy, Stress, Curiosity, Boldness, Social, Trust }
public enum FishCurrentState { Calm, Hungry, Tired, Stressed }

// Read-only presentation rules. Nothing here creates identity, writes state or saves.
public static class FishDetailsPresentation
{
    public const int LowTraitMax = 3, HighTraitMin = 7;
    // FishState marks stress as visibly apparent at 3. Hunger/rest use each controller's tuning.
    public const float VisibleStress = 3f;
    public static int Score(float value) => Mathf.Clamp(Mathf.RoundToInt(value), 0, 10);
    public static int Tenth(float value) => Mathf.RoundToInt(Mathf.Clamp(value, 0, 10) * 10);
    public static string Number(float value) => (Tenth(value) / 10f).ToString("0.#", CultureInfo.InvariantCulture) + "/10";
    public static float Value(FishState fish, FishDetailStat stat)
    {
        switch (stat)
        {
            case FishDetailStat.Hunger: return fish.hunger;
            case FishDetailStat.Energy: return fish.energy;
            case FishDetailStat.Stress: return fish.stress;
            case FishDetailStat.Curiosity: return fish.curiosity;
            case FishDetailStat.Boldness: return fish.bold;
            case FishDetailStat.Social: return fish.social;
            default: return fish.trust;
        }
    }
    public static string Label(FishDetailStat stat)
    {
        switch (stat)
        {
            case FishDetailStat.Hunger: return "HUNGER";
            case FishDetailStat.Energy: return "ENERGY";
            case FishDetailStat.Stress: return "STRESS";
            case FishDetailStat.Curiosity: return "CURIOSITY";
            case FishDetailStat.Boldness: return "BOLDNESS";
            case FishDetailStat.Social: return "SOCIAL";
            default: return "TRUST";
        }
    }
    static int TraitBand(float value) => Score(value) <= LowTraitMax ? 0 : Score(value) >= HighTraitMin ? 2 : 1;
    public static int PersonalityKey(FishState fish) => TraitBand(fish.bold) * 9 + TraitBand(fish.social) * 3 + TraitBand(fish.curiosity);
    public static string Personality(FishState fish)
    {
        string summary = "";
        Append(ref summary, TraitBand(fish.bold), "SHY", "BOLD");
        Append(ref summary, TraitBand(fish.social), "INDEPENDENT", "SOCIAL");
        Append(ref summary, TraitBand(fish.curiosity), "CAUTIOUS", "CURIOUS");
        return summary.Length == 0 ? "BALANCED TRAITS" : summary;
    }
    static void Append(ref string summary, int band, string low, string high)
    {
        if (band == 1) return;
        if (summary.Length != 0) summary += " • ";
        summary += band == 0 ? low : high;
    }
    public static FishCurrentState Current(FishState fish, FishController controller = null)
    {
        if (fish.stress >= VisibleStress) return FishCurrentState.Stressed;
        if (fish.hunger >= (controller != null ? controller.hungerToEat : 6f)) return FishCurrentState.Hungry;
        if (fish.energy <= (controller != null ? controller.energyToRest : 3f)) return FishCurrentState.Tired;
        return FishCurrentState.Calm;
    }
    public static string CurrentLabel(FishCurrentState state)
    {
        switch (state)
        {
            case FishCurrentState.Hungry: return "CURRENTLY: HUNGRY";
            case FishCurrentState.Tired: return "CURRENTLY: TIRED";
            case FishCurrentState.Stressed: return "CURRENTLY: STRESSED";
            default: return "CURRENTLY: CALM";
        }
    }
    public static string Bond(float trust)
    {
        int score = Score(trust);
        if (score <= 2) return "Still getting used to you.";
        if (score <= 4) return "Starting to recognize you.";
        if (score <= 6) return "Feels comfortable around you.";
        if (score <= 8) return "Trusts you.";
        return "Trusts you deeply.";
    }
    public static string Explanation(FishDetailStat stat)
    {
        // These describe executed FishState/FishController mechanics. The observer-only
        // Utility brain must not be presented as controlling exploration or social movement.
        switch (stat)
        {
            case FishDetailStat.Hunger: return "How much food this fish needs. When hungry enough and food is nearby, it swims over to eat.";
            case FishDetailStat.Energy: return "How rested this fish is. Swimming uses energy; resting near the reef restores it.";
            case FishDetailStat.Stress: return "Scares raise stress. Gentle touch and time reduce it. Higher stress also lowers curiosity.";
            case FishDetailStat.Curiosity: return "How curious this fish is right now. Curiosity settles lower as stress rises and returns as stress eases.";
            case FishDetailStat.Boldness: return "A shy-to-bold trait. Feeding can slowly build boldness; scares can lower it.";
            case FishDetailStat.Social: return "An independent-to-social trait. Feeding and gentle touch can build it over time; scares can lower it.";
            default: return "How comfortable this fish is with you. Feeding and gentle touch build trust; startling it reduces trust.";
        }
    }
    public static string PersonalDescription(FishState fish, FishDetailStat stat)
    {
        int score = Score(Value(fish, stat));
        string name = fish.fishName;
        if (stat == FishDetailStat.Boldness)
            return name + (score <= 2 ? " is very shy." : score <= 4 ? " leans shy." : score <= 6 ? " has balanced boldness." : score <= 8 ? " is bold." : " is very bold.");
        if (stat == FishDetailStat.Social)
            return name + (score <= 2 ? " is strongly independent." : score <= 4 ? " leans independent." : score <= 6 ? " has a balanced social trait." : score <= 8 ? " is social." : " is very social.");
        if (stat == FishDetailStat.Curiosity)
            return name + (score <= 2 ? " is very cautious right now." : score <= 4 ? " is cautious right now." : score <= 6 ? " is moderately curious." : score <= 8 ? " is curious." : " is extremely curious.");
        if (stat == FishDetailStat.Trust) return name + ": " + Bond(fish.trust);
        string level = score <= 2 ? "very low" : score <= 4 ? "low" : score <= 6 ? "moderate" : score <= 8 ? "high" : "very high";
        return name + "'s " + Label(stat).ToLowerInvariant() + " is " + level + ".";
    }
}
