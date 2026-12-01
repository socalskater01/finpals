using System;
using System.Collections.Generic;
using System.Linq;

// Small runtime history only; never serialized or attached to a saved FishState.
public sealed class FishDialoguePacing
{
    readonly FishDialogueSettings settings;
    readonly double[] lastIntent = Enumerable.Repeat(double.NegativeInfinity, Enum.GetValues(typeof(FishDialogueIntentType)).Length).ToArray();
    readonly List<string> recent = new List<string>();
    readonly Dictionary<string, double> objectTimes = new Dictionary<string, double>(16);
    readonly double idleReady;
    readonly IReadOnlyList<string> recentView;
    readonly double initialReady;
    double lastSpeech = double.NegativeInfinity;
    public long Sequence { get; private set; }
    public FishDialogueIntent LastIntent { get; private set; }
    public string LastTemplateId { get; private set; }
    public string LastEventId { get; private set; }
    public IReadOnlyList<string> RecentTemplates => recentView;
    public FishDialoguePacing(string fishId, double created, FishDialogueSettings settings = null)
    {
        this.settings = (settings ?? new FishDialogueSettings()).Copy();
        initialReady = created + 1 + FishDialogueTemplateLibrary.StableHash(fishId) % 1000 / 1000.0 * Math.Max(0, this.settings.initialStagger);
        idleReady = initialReady + Math.Max(0, this.settings.idleInitialDelay);
        recentView = recent.AsReadOnly();
    }
    public double Remaining(double now) => Math.Max(0, Math.Max(initialReady, lastSpeech + Math.Max(1, settings.normalCooldown)) - now);
    public double IntentRemaining(FishDialogueIntent intent, double now) => intent == null || intent.Type == FishDialogueIntentType.None ? 0 :
        Math.Max(0, lastIntent[(int)intent.Type] + RepeatDelay(intent) - now);
    double RepeatDelay(FishDialogueIntent i) => Math.Max(settings.normalCooldown, i.Tier == FishDialogueTier.Low ? settings.idleCooldown :
        i.Reason == FishDialogueReason.ActualMemory ? settings.memoryRepeatCooldown : settings.repeatIntentCooldown);
    public FishDialogueSuppression Suppression(FishDialogueIntent intent, double now)
    {
        if (intent == null || intent.Type == FishDialogueIntentType.None) return FishDialogueSuppression.NoOpportunity;
        if (double.IsNaN(now) || now < initialReady || (intent.Tier == FishDialogueTier.Low && now < idleReady)) return FishDialogueSuppression.Cooldown;
        if (intent.EventId != null && intent.EventId == LastEventId) return FishDialogueSuppression.Repetition;
        if (intent.Object != null && objectTimes.TryGetValue(intent.Object.RuntimeId + "/" + intent.Type, out var when) && now - when < settings.objectRepeatCooldown)
            return FishDialogueSuppression.Repetition;
        if (now - lastIntent[(int)intent.Type] < RepeatDelay(intent)) return FishDialogueSuppression.Repetition;
        float cooldown = intent.Important ? Math.Max(1, Math.Min(settings.normalCooldown, settings.importantCooldown)) : Math.Max(1, settings.normalCooldown);
        return now - lastSpeech < cooldown ? FishDialogueSuppression.Cooldown : FishDialogueSuppression.None;
    }
    public bool CanSpeak(FishDialogueIntent intent, double now) => Suppression(intent, now) == FishDialogueSuppression.None;
    public bool Commit(FishDialogueIntent intent, FishDialogueLine line, double now)
    {
        if (line == null || line.TemplateId == LastTemplateId || !CanSpeak(intent, now)) return false;
        lastSpeech = now; lastIntent[(int)intent.Type] = now; LastIntent = intent; LastTemplateId = line.TemplateId;
        if (intent.EventId != null) LastEventId = intent.EventId;
        if (intent.Object != null)
        {
            string key = intent.Object.RuntimeId + "/" + intent.Type;
            if (!objectTimes.ContainsKey(key) && objectTimes.Count >= 16)
                objectTimes.Remove(objectTimes.OrderBy(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).First().Key);
            objectTimes[key] = now;
        }
        Sequence++; recent.Add(line.TemplateId);
        while (recent.Count > Math.Max(2, Math.Min(5, settings.recentTemplateCount))) recent.RemoveAt(0);
        return true;
    }
}

// One tank clock, shared by all speakers. No event queue: stale opportunities expire.
public sealed class FishDialogueTankPacing
{
    readonly FishDialogueSettings settings;
    double lastShown = double.NegativeInfinity;
    double lastMemory = double.NegativeInfinity;
    public FishDialogueLine LastLine { get; private set; }
    public FishDialogueTankPacing(FishDialogueSettings settings) { this.settings = settings.Copy(); }
    public bool CanSpeak(FishDialogueIntent intent, double now) => intent != null && now - lastShown >= settings.TierGap(intent.Tier) &&
        (intent.Reason != FishDialogueReason.ActualMemory || now - lastMemory >= settings.memoryTankGap);
    public void Commit(double now, FishDialogueIntent intent = null, FishDialogueLine line = null)
    {
        lastShown = now; LastLine = line;
        if (intent?.Reason == FishDialogueReason.ActualMemory) lastMemory = now;
    }
}

public static class FishDialogueGreeting
{
    public static bool Prefer(FishObservation candidate, FishObservation current) => candidate != null && (current == null ||
        candidate.Trust + candidate.Social * .5f > current.Trust + current.Social * .5f ||
        (candidate.Trust + candidate.Social * .5f == current.Trust + current.Social * .5f && string.CompareOrdinal(candidate.FishId, current.FishId) < 0));
}

