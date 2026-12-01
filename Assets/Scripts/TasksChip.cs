using UnityEngine;
using UnityEngine.UI;

// The title screen's little TANK TASKS badge (top-left): "TASKS 2/3" and your streak, so the
// tasks are always a glance away without a big panel taking over the screen. Tap it to open
// today's full list right under it (tap again to fold it away). It glows gold while there's
// something new — a task finished since you last opened the list.
public class TasksChip : MonoBehaviour
{
    static Color GOLD => FinpalsUITheme.Current.Gold;
    const string K_SEEN = "pf_title_tasks_seen";          // "<day>|<tasks done>" when you last looked

    Image box, tickFill;
    Text label;
    GameObject panel;
    bool fresh;

    public static TasksChip Create(Transform parent, float x, float y)
    {
        var b = PixelUI.Button("TasksChip", parent, x, y, 136, 15, "", null);
        var chip = b.gameObject.AddComponent<TasksChip>();
        chip.box = b.GetComponent<Image>();
        chip.label = b.transform.Find("label").GetComponent<Text>();
        chip.label.alignment = TextAnchor.UpperLeft;
        PixelUI.Place(chip.label.rectTransform, 16, 4, 116, 7);
        var tb = PixelUI.Box("tick", b.transform, 5, 4, 7, 7, PixelUI.BG, PixelUI.LINE_DIM);       // filled when all 3 are done
        chip.tickFill = PixelUI.Fill("on", tb.transform, 2, 2, 3, 3, PixelUI.LINE);
        b.onClick.AddListener(chip.Toggle);

        chip.panel = TasksPanel.Create(parent, true).gameObject;           // the full list, folded away
        var prt = (RectTransform)chip.panel.transform;
        prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0f, 1f);
        prt.anchoredPosition = new Vector2(x, -(y + 18f));
        chip.panel.SetActive(false);
        chip.panel.AddComponent<Button>().onClick.AddListener(chip.Toggle);   // tap the list to fold it
        DailyTasks.Changed += chip.Refresh;
        chip.Refresh();
        return chip;
    }

    void OnDestroy() { DailyTasks.Changed -= Refresh; }

    static int DoneCount()
    {
        int n = 0;
        for (int i = 0; i < DailyTasks.Count; i++) if (DailyTasks.Done(i)) n++;
        return n;
    }

    static string Key() => System.DateTime.Now.ToString("yyyyMMdd") + "|" + DoneCount();

    void Refresh()
    {
        int done = DoneCount(), s = DailyTasks.Streak;
        label.text = "TASKS " + done + "/" + DailyTasks.Count + (s > 0 ? "  CARE " + s : "");
        tickFill.gameObject.SetActive(DailyTasks.AllComplete);
        fresh = done > 0 && PlayerPrefs.GetString(K_SEEN, "") != Key();
    }

    void Toggle()
    {
        bool open = !panel.activeSelf;
        panel.SetActive(open);
        if (open) { PlayerPrefs.SetString(K_SEEN, Key()); PlayerPrefs.Save(); fresh = false; }
    }

    void Update()
    {
        dayTick -= Time.unscaledDeltaTime;
        if (dayTick <= 0) { dayTick = 1; DailyTasks.RefreshDay(); }
        // something new: the outline and label pulse gold until you look
        float p = fresh ? 0.5f + 0.5f * Mathf.Sin(Time.time * 4f) : 0f;
        var line = Color.Lerp(PixelUI.LINE, GOLD, p);
        if (lastLine == line && lastOpen == panel.activeSelf) return;
        lastLine = line; lastOpen = panel.activeSelf;
        PixelUI.SetBoxColors(box, panel.activeSelf ? PixelUI.BG_HOVER : PixelUI.BG_BTN, line);
        label.color = line;
    }
    float dayTick;
    Color lastLine;
    bool lastOpen;
}
