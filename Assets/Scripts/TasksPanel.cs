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
        PixelUI.Label("Intro", root, 2, 2, 440, 9, "A LITTLE CARE, AT YOUR PACE", TankMenuStyle.Muted);
        for (int i = 0; i < DailyTasks.Count; i++)
        {
            var row = PixelUI.Box("Task" + i, root, 0, 18 + i * 43, 444, 39, TankMenuStyle.Row, PixelUI.LINE_DIM);
            var check = PixelUI.Box("Check", row.transform, 8, 9, 11, 11, TankMenuStyle.Navy, TankMenuStyle.Aqua);
            var tick = PixelUI.Fill("Done", check.transform, 3, 3, 5, 5, TankMenuStyle.Aqua);
            var title = PixelUI.Label("Title", row.transform, 28, 6, 310, 9, "", TankMenuStyle.Text);
            var progress = PixelUI.Label("Progress", row.transform, 28, 18, 296, 9, "", TankMenuStyle.Muted);
            panel.rows.Add((check, tick, title, progress));
            SeaGlassUI.Fill("Track", row.transform, 28, 30, panel.progressWidth, 4, PixelUI.SEG_OFF, 2);
            panel.progressBars.Add(SeaGlassUI.Fill("ProgressBar", row.transform, 28, 30, 0, 4, TankMenuStyle.Aqua, 2));
            PixelUI.Icon("Shell", row.transform, 350, 12, PixelUI.UISprite("shell"), Color.white);
            panel.rewards.Add(PixelUI.Label("Reward", row.transform, 365, 14, 72, 9, "", TankMenuStyle.Gold));
        }
        panel.streakText = PixelUI.Label("Care", root, 2, 151, 440, 9, "", TankMenuStyle.Text);
        panel.timerText = PixelUI.Label("Timer", root, 2, 165, 440, 9, "", TankMenuStyle.Muted);
        DailyTasks.Changed -= panel.Refresh; DailyTasks.Changed += panel.Refresh;
        panel.Refresh();
        return panel;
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
            PixelUI.Button("Back", t, (w - 56) / 2, h - 20, 56, 15, "BACK", () => OnBack?.Invoke());
        }
        DailyTasks.Changed -= Refresh; DailyTasks.Changed += Refresh;
        Refresh();
    }

    void OnDestroy() { DailyTasks.Changed -= Refresh; }
    void OnEnable() { if (rows.Count > 0) { DailyTasks.Changed -= Refresh; DailyTasks.Changed += Refresh; Refresh(); } }
    void OnDisable() { DailyTasks.Changed -= Refresh; }

    float tick;
    void Update()
    {
        tick -= Time.unscaledDeltaTime;
        if (tick <= 0f) { tick = 1f; DailyTasks.RefreshDay(); RefreshTimer(); }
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
        streakText.text = DailyTasks.AllComplete ? "ALL DONE! CARE DAYS: " + s
                        : (compact ? "ALL 3: +20 SHELLS +1 PEARL" : "ALL 3: +20 SHELLS +1 PEARL");
        RefreshTimer();
    }

    void RefreshTimer()
    {
        if (timerText == null) return;
        var u = DailyTasks.UntilNewTasks;
        timerText.text = "NEW IN " + (int)u.TotalHours + "H " + u.Minutes + "M";
    }
}
