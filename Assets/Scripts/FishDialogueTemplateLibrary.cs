using System;
using System.Collections.Generic;
using System.Linq;

// A future optional generator can implement this boundary without becoming a controller.
public interface IFishDialogueGenerator
{
    FishDialogueLine Generate(FishDialogueContext context, FishDialogueIntent intent, long sequence, IReadOnlyList<string> recentTemplateIds, FishDialogueLine lastTankLine = null);
}

public static class FishDialogueTemplateLibrary
{
    public static FishDialogueTone Tone(FishObservation o)
    {
        if (o.Bold <= 3) return FishDialogueTone.Shy;
        if (o.Social <= 3) return FishDialogueTone.Independent;
        if (o.Bold >= 7) return FishDialogueTone.Bold;
        if (o.Curiosity >= 7) return FishDialogueTone.Curious;
        if (o.Social >= 7) return FishDialogueTone.Social;
        return FishDialogueTone.Neutral;
    }
    public static IReadOnlyList<FishDialogueLine> Lines(FishDialogueIntentType intent, FishDialogueTone tone) => FishDialogueVoices.Lines(intent, tone);
    public static uint StableHash(string value)
    {
        uint hash = 2166136261; foreach (char c in value ?? "") hash = unchecked((hash ^ c) * 16777619); return hash;
    }
}

public sealed class TemplateDialogueGenerator : IFishDialogueGenerator
{
    public FishDialogueLine Generate(FishDialogueContext c, FishDialogueIntent intent, long sequence, IReadOnlyList<string> recentTemplateIds, FishDialogueLine lastTankLine = null)
    {
        if (c == null || !c.Valid || intent == null || intent.FishId != c.Observation.FishId || intent.Type == FishDialogueIntentType.None) return null;
        var candidates = FishDialogueTemplateLibrary.Lines(intent.Type, FishDialogueTemplateLibrary.Tone(c.Observation));
        if (candidates.Count == 0) return null;
        uint hash = FishDialogueTemplateLibrary.StableHash(c.Observation.FishId + "|" + intent.Type + "|" + sequence);
        string last = recentTemplateIds != null && recentTemplateIds.Count > 0 ? recentTemplateIds[recentTemplateIds.Count - 1] : null;
        // Prefer avoiding the whole short history, then at least avoid the last line.
        for (int pass = 0; pass < 2; pass++) for (int i = 0; i < candidates.Count; i++)
        {
            var line = candidates[(int)((hash + (uint)i) % (uint)candidates.Count)];
            if (line.TemplateId != last && line.TemplateId != lastTankLine?.TemplateId && line.Text != lastTankLine?.Text && (pass == 1 || recentTemplateIds == null || !recentTemplateIds.Contains(line.TemplateId))) return line;
        }
        return null;
    }
}


