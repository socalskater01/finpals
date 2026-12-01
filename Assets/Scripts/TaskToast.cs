using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// A little banner that drops in at the top of the tank when you finish a tank task
// ("TASK DONE: FEED 4 HUNGRY FISH +20") or all three ("ALL TASKS DONE! STREAK 3 +1 PEARL").
public class TaskToast : MonoBehaviour
{
    readonly Queue<(string text, string icon, int amount)> queue = new Queue<(string, string, int)>();
    RectTransform banner;
    Text label, amountText;
    Image icon;
    GameObject ownedCanvas;
    float t = -1f;
    const float IN = 0.25f, HOLD = 2.4f, OUT = 0.3f;

    void Start()
    {
        var canvas = PixelUI.CreateCanvas("TaskToasts", 110);   // above the menus too
        ownedCanvas = canvas.gameObject;
        var box = PixelUI.Box("Banner", canvas.transform, 0, 0, 284, 17, PixelUI.BG, PixelUI.LINE);
        banner = box.rectTransform;
        banner.anchorMin = banner.anchorMax = banner.pivot = new Vector2(0.5f, 1f);
        label = PixelUI.Label("text", banner, 6, 4, 226, 9, "", PixelUI.TEXT);
        icon = PixelUI.Icon("icon", banner, 238, 3, PixelUI.UISprite("shell"), Color.white);
        amountText = PixelUI.Label("amount", banner, 252, 4, 30, 9, "", PixelUI.LINE);
        banner.gameObject.SetActive(false);
        foreach (var graphic in banner.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
        DailyTasks.TaskDone += OnTask;
        DailyTasks.AllDone += OnAll;
    }

    void OnTask(string text, int shells) => queue.Enqueue(("TASK DONE: " + text, "shell", shells));
    void OnAll(int streak, int shells, int pearls) => queue.Enqueue(("ALL DONE! +" + shells + " SHELLS", "pearl", pearls));
    void OnDestroy() { DailyTasks.TaskDone -= OnTask; DailyTasks.AllDone -= OnAll; if (ownedCanvas != null) Destroy(ownedCanvas); }

    void Update()
    {
        if (t < 0f)
        {
            if (queue.Count == 0) return;
            var (text, ic, amount) = queue.Dequeue();
            label.text = text;
            icon.sprite = PixelUI.UISprite(ic);
            if (icon.sprite != null) icon.rectTransform.sizeDelta = icon.sprite.rect.size;
            amountText.text = "+" + amount;
            banner.gameObject.SetActive(true);
            t = 0f;
        }
        t += Time.unscaledDeltaTime;
        float y = t < IN ? Mathf.Lerp(20f, -6f, t / IN) : t < IN + HOLD ? -6f : Mathf.Lerp(-6f, 20f, (t - IN - HOLD) / OUT);
        banner.anchoredPosition = new Vector2(0f, Mathf.Round(y));
        if (t >= IN + HOLD + OUT) { banner.gameObject.SetActive(false); t = -1f; }
    }
}
