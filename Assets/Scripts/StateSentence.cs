using UnityEngine;
using System.Text;

// Builds the exact line the brain will read in Stage 3 (minus the "-> goal").
public static class StateSentence
{
    public static string Build(FishController fish)
    {
        FishState s = fish.State;
        var env = TankEnvironment.Instance;
        Vector2 p = fish.transform.position;

        int I(float v)  => Mathf.RoundToInt(v);
        int Ud(float d) => Mathf.RoundToInt(d * 3f);

        var sb = new StringBuilder();
        sb.Append($"fish {s.fishName} zone {(env != null ? env.ZoneOf(p) : 0)} | ");
        sb.Append($"hunger {I(s.hunger)} energy {I(s.energy)} stress {I(s.stress)} curiosity {I(s.curiosity)} | ");
        sb.Append($"bold {I(s.bold)} social {I(s.social)} stage {s.StageName} | ");

        FoodPellet food = fish.NearestFood();
        if (food != null) { float d = Vector2.Distance(p, food.transform.position); sb.Append($"food {TankEnvironment.Band(d)} {Ud(d)} "); }
        else sb.Append("food none 0 ");

        sb.Append("shadow none ");

        FishController friend = fish.NearestFriend();
        if (friend != null) { float d = Vector2.Distance(p, friend.transform.position); sb.Append($"friend {friend.State.fishName} {TankEnvironment.Band(d)} {Ud(d)} "); }
        else sb.Append("friend none far 0 ");

        if (env != null && env.bubbles != null) { float d = Vector2.Distance(p, env.bubbles.position); sb.Append($"bubble {TankEnvironment.Band(d)} {Ud(d)} "); }
        else sb.Append("bubble far 0 ");

        if (env != null && env.reef != null) { float d = Vector2.Distance(p, env.reef.position); sb.Append($"reef {TankEnvironment.Band(d)} {Ud(d)} "); }
        else sb.Append("reef far 0 ");

        float wall = env != null ? env.WallDistance(p) : 0f;
        sb.Append($"wall {TankEnvironment.Band(wall)} {Ud(wall)} | ");
        sb.Append($"last {s.lastAction} | time {(env != null ? env.TimeWord : "day")}");
        return sb.ToString();
    }
}
