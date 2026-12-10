using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Today's TANK TASKS as a pixel panel: a tick box, the task, progress and reward for each, plus
// your streak and when the next set arrives. Used full-size in the tank menu (roster -> TASKS)
// and compact on the title screen. Refreshes itself whenever the tasks change.
public class TasksPanel : MonoBehaviour
{
    public System.Action OnBack;
    readonly List<(Image box, Image tick, Text text, Text prog)> rows = new List<(Image, Image, Text, Text)>();
    Text streakText, timerText;
    readonly List<Image> progressBars = new List<Image>();
    bool compact, embedded;
    float progressWidth = 224;
    readonly List<Text> rewards = new List<Text>();

    public static TasksPanel CreateEmbedded(Transform parent)
    {
        var root = PixelUI.Rect("TasksPanel", parent, 0, 0, TankMenuStyle.PageWidth, TankMenuStyle.PageHeight);
        var panel = root.gameObject.AddComponent<TasksPanel>();
        panel.embedded = true;
        panel.progressWidth = 296;
        panel.streakText = PixelUI.Label("Care", root, 2, 2, 300, 9, "", TankMenuStyle.Muted);
        panel.timerText = PixelUI.Label("Timer", root, 240, 2, 202, 9, "", TankMenuStyle.Muted, PixelUI.FONT, TextAnchor.UpperRight);
        for (int i = 0; i < DailyTasks.Count; i++)
        {
            var row = PixelUI.Box("Task" + i, root, 0, 16 + i * 38, 444, 35, TankMenuStyle.Row, PixelUI.LINE_DIM);
            var check = PixelUI.Box("Check", row.transform, 8, 8, 11, 11, TankMenuStyle.Navy, TankMenuStyle.Aqua);
            var tick = PixelUI.Fill("Done", check.transform, 3, 3, 5, 5, TankMenuStyle.Aqua);
            var title = PixelUI.Label("Title", row.transform, 28, 5, 310, 9, "", TankMenuStyle.Text);
            var progress = PixelUI.Label("Progress", row.transform, 28, 16, 296, 9, "", TankMenuStyle.Muted);
            panel.rows.Add((check, tick, title, progress));
            SeaGlassUI.Fill("Track", row.transform, 28, 27, panel.progressWidth, 4, PixelUI.SEG_OFF, 2);
            panel.progressBars.Add(SeaGlassUI.Fill("ProgressBar", row.transform, 28, 27, 0, 4, TankMenuStyle.Aqua, 2));
            PixelUI.Icon("Shell", row.transform, 350, 11, PixelUI.UISprite("shell"), Color.white);
            panel.rewards.Add(PixelUI.Label("Reward", row.transform, 365, 13, 72, 9, "", TankMenuStyle.Gold));
        }
        panel.BuildGoals(root);
        DailyTasks.Changed -= panel.Refresh; DailyTasks.Changed += panel.Refresh;
        CareRewards.Changed -= panel.Refresh; CareRewards.Changed += panel.Refresh;
        panel.Refresh();
        return panel;
    }

    // ---- weekly chest + care-day milestones (tank menu only) --------------------------------
    Image weekBox, careBox;
    readonly List<Image> pips = new List<Image>();
    Text weekTitle, weekLine, careTitle, careLine;
    Button weekClaim, careClaim;
    Image careIcon2; Text careReward2; Image careIcon1; Text careReward1;

    void BuildGoals(RectTransform root)
    {
        weekBox = PixelUI.Box("WeeklyChest", root, 0, 132, 218, 46, TankMenuStyle.Row, PixelUI.LINE_DIM);
        PixelUI.Icon("Chest", weekBox.transform, 8, 8, PixelUI.UISprite("gift_icon"), Color.white);
        weekTitle = PixelUI.Label("Title", weekBox.transform, 28, 6, 120, 9, "WEEKLY CHEST", TankMenuStyle.Text);
        for (int d = 0; d < 7; d++)
            pips.Add(SeaGlassUI.Fill("Day" + d, weekBox.transform, 28 + d * 13, 20, 10, 6, PixelUI.SEG_OFF, 2));
        weekLine = PixelUI.Label("Line", weekBox.transform, 28, 31, 186, 9, "", TankMenuStyle.Muted);
        weekClaim = TankMenuStyle.Button("ClaimWeek", weekBox.transform, 142, 10, 68, 20, "OPEN", () => { CareRewards.ClaimWeek(); TaskToast.Show("WEEKLY CHEST OPENED!", "pearl", CareRewards.WeekPearls); }, positive: true, hitPadding: 0);

        careBox = PixelUI.Box("CareDays", root, 226, 132, 218, 46, TankMenuStyle.Row, PixelUI.LINE_DIM);
        PixelUI.Icon("Star", careBox.transform, 9, 9, PixelUI.UISprite("star_on"), Color.white);
        careTitle = PixelUI.Label("Title", careBox.transform, 28, 6, 120, 9, "", TankMenuStyle.Text);
        careLine = PixelUI.Label("Line", careBox.transform, 28, 18, 186, 9, "", TankMenuStyle.Muted);
        careIcon1 = PixelUI.Icon("Shell", careBox.transform, 28, 29, PixelUI.UISprite("shell"), Color.white);
        careReward1 = PixelUI.Label("Shells", careBox.transform, 41, 31, 40, 9, "", TankMenuStyle.Gold);
        careIcon2 = PixelUI.Icon("Pearl", careBox.transform, 80, 30, PixelUI.UISprite("pearl"), Color.white);
        careReward2 = PixelUI.Label("Pearls", careBox.transform, 91, 31, 40, 9, "", TankMenuStyle.Gold);
        careClaim = TankMenuStyle.Button("ClaimCare", careBox.transform, 142, 10, 68, 20, "CLAIM", () => { int i = CareRewards.NextMilestone; if (CareRewards.ClaimMilestone()) TaskToast.Show(CareRewards.Milestones[i] + " CARE DAYS! THANK YOU!", "pearl", CareRewards.MilestoneReward(i).pearls); }, positive: true, hitPadding: 0);
    }

    void RefreshGoals()
    {
        if (weekBox == null) return;
        int days = CareRewards.WeekDays;
        for (int d = 0; d < pips.Count; d++)
            pips[d].color = d < days ? (d < CareRewards.WeekGoal ? FinpalsUITheme.Current.Positive : TankMenuStyle.Gold)
                          : d == CareRewards.WeekGoal - 1 ? Color.Lerp(PixelUI.SEG_OFF, TankMenuStyle.Gold, .35f) : PixelUI.SEG_OFF;
        bool ready = CareRewards.WeekReady, claimed = CareRewards.WeekClaimed;
        weekClaim.gameObject.SetActive(ready);
        var u = CareRewards.UntilNewWeek;
        weekLine.text = claimed ? "OPENED! NEW CHEST IN " + Mathf.Max(0, (int)u.TotalDays) + "D " + u.Hours + "H"
                      : ready ? "+" + CareRewards.WeekShells + " SHELLS +" + CareRewards.WeekPearls + " PEARLS"
                      : days + "/" + CareRewards.WeekGoal + " DAYS ALL DONE: +" + CareRewards.WeekPearls + " PEARLS";
        weekLine.color = ready ? TankMenuStyle.Gold : TankMenuStyle.Muted;
        PixelUI.SetBoxColors(weekBox, TankMenuStyle.Row, ready ? TankMenuStyle.Gold : PixelUI.LINE_DIM);

        int i = CareRewards.NextMilestone, streak = DailyTasks.Streak;
        careTitle.text = "CARE DAYS " + streak;
        bool msReady = CareRewards.MilestoneReady;
        careClaim.gameObject.SetActive(msReady);
        PixelUI.SetBoxColors(careBox, TankMenuStyle.Row, msReady ? TankMenuStyle.Gold : PixelUI.LINE_DIM);
        if (i < 0)
        {
            careLine.text = "EVERY MILESTONE REACHED!";
            careIcon1.gameObject.SetActive(false); careReward1.gameObject.SetActive(false);
            careIcon2.gameObject.SetActive(false); careReward2.gameObject.SetActive(false);
            return;
        }
        careLine.text = msReady ? CareRewards.Milestones[i] + " DAYS REACHED!" : "GIFT AT " + CareRewards.Milestones[i] + " CARE DAYS";
        var r = CareRewards.MilestoneReward(i);
        careIcon1.gameObject.SetActive(r.shells > 0); careReward1.gameObject.SetActive(r.shells > 0);
        careIcon2.gameObject.SetActive(r.pearls > 0); careReward2.gameObject.SetActive(r.pearls > 0);
        careReward1.text = "+" + r.shells; careReward2.text = "+" + r.pearls;
        float x = 28;
        if (r.shells > 0) { PixelUI.Place(careIcon1.rectTransform, x, 29, 11, 10); PixelUI.Place(careReward1.rectTransform, x + 13, 31, 40, 9); x += 13 + careReward1.text.Length * 6 + 8; }
        if (r.pearls > 0) { PixelUI.Place(careIcon2.rectTransform, x, 30, 9, 8); PixelUI.Place(careReward2.rectTransform, x + 11, 31, 40, 9); }
    }

    public static TasksPanel Create(Transform parent, bool compact)
    {
        int w = compact ? 176 : 262, h = compact ? 68 : 170;
        var box = PixelUI.Box("TasksPanel", parent, 0, 0, w, h, PixelUI.BG, PixelUI.LINE);
        var p = box.gameObject.AddComponent<TasksPanel>();
        p.compact = compact;
        p.Build(w, h);
        return p;
    }

    void Build(int w, int h)
    {
        var t = transform;
        if (compact)
        {
            PixelUI.Label("title", t, 6, 4, w - 12, 9, "TODAY'S TANK TASKS", PixelUI.LINE);
            for (int i = 0; i < DailyTasks.Count; i++)
            {
                float y = 16 + i * 10;
                var bx = PixelUI.Box("tick" + i, t, 6, y, 7, 7, PixelUI.BG_BTN, PixelUI.LINE_DIM);
                var tk = PixelUI.Fill("on", bx.transform, 2, 2, 3, 3, PixelUI.LINE);
                var tx = PixelUI.Label("task" + i, t, 16, y + 1, w - 44, 6, "", PixelUI.TEXT); tx.font = UIArt.TinyFont();
                var pr = PixelUI.Label("prog" + i, t, w - 28, y + 1, 22, 6, "", PixelUI.MUTED, PixelUI.FONT, TextAnchor.UpperRight); pr.font = UIArt.TinyFont();
                rows.Add((bx, tk, tx, pr));
            }
            streakText = PixelUI.Label("care", t, 6, 49, w - 12, 6, "", PixelUI.MUTED); streakText.font = UIArt.TinyFont();
            timerText = PixelUI.Label("timer", t, 6, 59, w - 12, 6, "", PixelUI.MUTED); timerText.font = UIArt.TinyFont();
        }
        else
        {
            PixelUI.Label("title", t, 0, 6, w, 14, "TANK TASKS", PixelUI.LINE, PixelUI.FONT_BIG, TextAnchor.UpperCenter);
            var subtitle = PixelUI.Label("subtitle", t, 0, 23, w, 7, "A LITTLE CARE, AT YOUR PACE", PixelUI.MUTED, PixelUI.FONT, TextAnchor.UpperCenter);
            subtitle.font = UIArt.TinyFont();
            for (int i = 0; i < DailyTasks.Count; i++)
            {
                float y = 42 + i * 26;
                var bx = PixelUI.Box("tick" + i, t, 10, y, 11, 11, PixelUI.BG_BTN, PixelUI.LINE);
                var tk = PixelUI.Fill("on", bx.transform, 3, 3, 5, 5, PixelUI.LINE);
                var tx = PixelUI.Label("task" + i, t, 28, y + 2, 170, 9, "", PixelUI.TEXT);
                var pr = PixelUI.Label("prog" + i, t, w - 64, y + 2, 54, 9, "", PixelUI.MUTED, PixelUI.FONT, TextAnchor.UpperRight);
                rows.Add((bx, tk, tx, pr));
                SeaGlassUI.Fill("track" + i, t, 28, y + 15, w - 38, 4, PixelUI.SEG_OFF, 2);
                progressBars.Add(SeaGlassUI.Fill("progress" + i, t, 28, y + 15, 0, 4, PixelUI.LINE, 2));
            }
            streakText = PixelUI.Label("care", t, 10, 125, w - 20, 9, "", PixelUI.TEXT);
            timerText = PixelUI.Label("timer", t, 10, 138, w - 20, 7, "", PixelUI.MUTED); timerText.font = UIArt.TinyFont();
            PixelUI.Button("Back", t, (w - 56) / 2, h - 22, 56, PixelUI.BTN_SMALL_H, "BACK", () => OnBack?.Invoke());
        }
        DailyTasks.Changed -= Refresh; DailyTasks.Changed += Refresh;
        Refresh();
    }

    void OnDestroy() { DailyTasks.Changed -= Refresh; CareRewards.Changed -= Refresh; }
    void OnEnable() { if (rows.Count > 0) { DailyTasks.Changed -= Refresh; DailyTasks.Changed += Refresh; if (embedded) { CareRewards.Changed -= Refresh; CareRewards.Changed += Refresh; } Refresh(); } }
    void OnDisable() { DailyTasks.Changed -= Refresh; CareRewards.Changed -= Refresh; }

    float tick;
    void Update()
    {
        tick -= Time.unscaledDeltaTime;
        if (tick <= 0f) { tick = 1f; DailyTasks.RefreshDay(); RefreshTimer(); if (embedded && weekBox != null && pipsDirty()) RefreshGoals(); }
    }

    void Refresh()
    {
        var tasks = DailyTasks.Tasks;
        for (int i = 0; i < rows.Count && i < tasks.Length; i++)
        {
            bool done = DailyTasks.Done(i);
            var r = rows[i];
            r.tick.gameObject.SetActive(done);
            r.text.text = tasks[i].text;
            r.text.color = done ? PixelUI.MUTED : PixelUI.TEXT;
            r.prog.text = done ? (compact ? "DONE" : "DONE!") : DailyTasks.Progress(i) + "/" + tasks[i].target + (compact ? "" : "  +" + tasks[i].shells);
            if (embedded)
            {
                r.prog.text = done ? "COMPLETED" : DailyTasks.Progress(i) + " / " + tasks[i].target + " COMPLETE";
                rewards[i].text = "+" + tasks[i].shells;
                PixelUI.SetBoxColors(r.box.transform.parent.GetComponent<Image>(), FinpalsUITheme.Current.BackgroundCard,
                    done ? FinpalsUITheme.Current.Positive : PixelUI.LINE_DIM);
                progressBars[i].color = done ? FinpalsUITheme.Current.Positive : FinpalsUITheme.Current.Turquoise;
            }
            if (i < progressBars.Count) progressBars[i].rectTransform.sizeDelta = new Vector2(progressWidth * Mathf.Clamp01((float)DailyTasks.Progress(i) / tasks[i].target), 4);
        }
        int s = DailyTasks.Streak;
        streakText.text = DailyTasks.AllComplete ? (embedded ? "ALL DONE TODAY! SEE YOU TOMORROW" : "ALL DONE! CARE DAYS: " + s)
                        : "ALL 3: +20 SHELLS +1 PEARL";
        RefreshTimer();
        RefreshGoals();
    }

    string lastWeek;
    bool pipsDirty() { string w = CareRewards.WeekId + CareRewards.WeekDays + CareRewards.WeekClaimed; if (w == lastWeek) return false; lastWeek = w; return true; }

    void RefreshTimer()
    {
        if (timerText == null) return;
        var u = DailyTasks.UntilNewTasks;
        timerText.text = (embedded ? "NEW TASKS IN " : "NEW IN ") + (int)u.TotalHours + "H " + u.Minutes + "M";
    }
}
