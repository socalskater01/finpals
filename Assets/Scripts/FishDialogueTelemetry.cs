using System;
using System.Text;
using System.Diagnostics;

// Only development builds retain counters. No static state, histories or save writes.
public sealed class FishDialogueTelemetry
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public long Opportunities { get; private set; }
    public long Shown { get; private set; }
    readonly long[] suppressed = new long[7], intents = new long[19];
    long repeatedTemplates, repeatedIntents;
    long tankRepeatedTemplates, tankRepeatedIntents;
    string lastTankTemplate;
    FishDialogueIntentType lastTankIntent;
    readonly System.Collections.Generic.HashSet<string> phrases = new System.Collections.Generic.HashSet<string>();
    string lastText;
    long tankRepeatedText;
    double first = double.NaN, last = double.NaN;
    int burst, maximumBurst;
    public long Suppressed(FishDialogueSuppression reason) => suppressed[(int)reason];
    public long IntentCount(FishDialogueIntentType intent) => intents[(int)intent];
#endif
    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public void Opportunity()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Opportunities++;
#endif
    }
    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public void Suppress(FishDialogueSuppression reason)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        suppressed[(int)reason]++;
#endif
    }
    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public void Show(FishDialogueIntent intent, FishDialogueLine line, FishDialoguePacing pacing, double now)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (line.TemplateId == pacing.LastTemplateId) repeatedTemplates++;
        if (intent.Type == pacing.LastIntent?.Type) repeatedIntents++;
        if (line.TemplateId == lastTankTemplate) tankRepeatedTemplates++;
        if (Shown > 0 && intent.Type == lastTankIntent) tankRepeatedIntents++;
        lastTankTemplate = line.TemplateId; lastTankIntent = intent.Type;
        if (line.Text == lastText) tankRepeatedText++;
        lastText = line.Text; if (phrases.Count < 256) phrases.Add(line.Text);
        burst = !double.IsNaN(last) && now - last < 10 ? burst + 1 : 1;
        maximumBurst = Math.Max(burst, maximumBurst);
        if (double.IsNaN(first)) first = now;
        last = now; Shown++; intents[(int)intent.Type]++;
#endif
    }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public string Report()
    {
        var b = new StringBuilder();
        b.AppendLine("Opportunities=" + Opportunities + " (one non-None candidate per fish per paced evaluation; not unique events)");
        b.AppendLine("Shown=" + Shown + "; mean seconds between bubbles=" + (Shown > 1 ? ((last - first) / (Shown - 1)).ToString("F2") : "n/a"));
        b.AppendLine("Repeated template rate=" + (Shown > 0 ? (100d * repeatedTemplates / Shown).ToString("F2") : "0") + "%; repeated intent rate=" +
            (Shown > 0 ? (100d * repeatedIntents / Shown).ToString("F2") : "0") + "% (compared with same fish's preceding speech)");
        b.AppendLine("Maximum consecutive speakers=" + maximumBurst + " (burst = successive starts less than 10s apart)");
        b.AppendLine("Tank-adjacent template repeat rate=" + (Shown > 1 ? (100d * tankRepeatedTemplates / (Shown - 1)).ToString("F2") : "0") +
            "%; tank-adjacent intent repeat rate=" + (Shown > 1 ? (100d * tankRepeatedIntents / (Shown - 1)).ToString("F2") : "0") + "% (across all fish)");
        b.AppendLine("Distinct rendered phrases=" + phrases.Count + "; adjacent repeated text=" + tankRepeatedText);
        foreach (FishDialogueSuppression r in Enum.GetValues(typeof(FishDialogueSuppression))) if (r != FishDialogueSuppression.None && r != FishDialogueSuppression.NoOpportunity) b.AppendLine("Suppressed " + r + "=" + suppressed[(int)r]);
        foreach (FishDialogueIntentType i in Enum.GetValues(typeof(FishDialogueIntentType))) if (i != FishDialogueIntentType.None) b.AppendLine(i + "=" + intents[(int)i]);
        return b.ToString();
    }
#endif
}
