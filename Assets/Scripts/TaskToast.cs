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
    static TaskToast instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; }

    // Any system can drop a banner in: Show("LEVEL 3!", "shell", 30). amount 0 hides the reward.
    public static void Show(string text, string icon = "shell", int amount = 0)
    {
        if (instance == null) instance = FindFirstObjectByType<TaskToast>();
        if (instance == null) instance = new GameObject("TaskToast").AddComponent<TaskToast>();
        instance.queue.Enqueue((text, icon, amount));
    }

    void Awake() { if (instance == null) instance = this; }

    void Start()
    {
        var canvas = PixelUI.CreateCanvas("TaskToasts", 110);   // above the menus too
        ownedCanvas = canvas.gameObject;
        var box = PixelUI.Box("Banner", canvas.transform, 0, 0, 284, 17, PixelUI.BG, PixelUI.LINE);
        banner = box.rectTransform;
        banner.anchorMin = banner.anchorMax = banner.pivot = new Vector2(0.5f, 1f);
        label = PixelUI.Label("text", banner, 6, 4, 226, 9, "", PixelUI.TEXT, PixelUI.FONT, TextAnchor.MiddleCenter);
        icon = PixelUI.Icon("icon", banner, 238, 3, PixelUI.UISprite("shell"), Color.white);
        amountText = PixelUI.Label("amount", banner, 252, 4, 30, 9, "", PixelUI.LINE, PixelUI.FONT, TextAnchor.MiddleLeft);
        banner.gameObject.SetActive(false);
        foreach (var graphic in banner.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
        DailyTasks.TaskDone += OnTask;
        DailyTasks.AllDone += OnAll;
    }

    void OnTask(string text, int shells) => queue.Enqueue(("TASK DONE: " + text, "shell", shells));
    void OnAll(int streak, int shells, int pearls) => queue.Enqueue(("ALL DONE! +" + shells + " SHELLS", "pearl", pearls));
    void OnDestroy() { DailyTasks.TaskDone -= OnTask; DailyTasks.AllDone -= OnAll; if (ownedCanvas != null) Destroy(ownedCanvas); if (instance == this) instance = null; }

    void Update()
    {
        if (t < 0f)
        {
            if (queue.Count == 0 || banner == null || HatchCelebration.Active) return;   // held while a fry hatch is celebrated
            var (text, ic, amount) = queue.Dequeue();
            icon.sprite = PixelUI.UISprite(ic);
            icon.gameObject.SetActive(amount > 0);
            amountText.text = amount > 0 ? "+" + amount : "";
            Layout(text, amount > 0);
            banner.gameObject.SetActive(true);
            t = 0f;
        }
        t += Time.unscaledDeltaTime;
        float y = t < IN ? Mathf.Lerp(20f, -6f, t / IN) : t < IN + HOLD ? -6f : Mathf.Lerp(-6f, 20f, (t - IN - HOLD) / OUT);
        banner.anchoredPosition = new Vector2(0f, Mathf.Round(y));
        if (t >= IN + HOLD + OUT) { banner.gameObject.SetActive(false); t = -1f; }
    }

    // The banner hugs its message, centred on the screen, with the text centred inside it and the
    // reward (if any) right after it. Long messages wrap onto a second line instead of running off.
    void Layout(string text, bool reward)
    {
        const float PAD = 10, H1 = 17, LINE = 12;
        float screenW = ((RectTransform)ownedCanvas.transform).rect.width;
        float maxW = Mathf.Max(160f, Mathf.Min(360f, screenW - 16f));
        float iconW = reward && icon.sprite != null ? Px.ArtW(icon.sprite) : 0f;
        amountText.horizontalOverflow = HorizontalWrapMode.Overflow;
        float rewardW = reward ? 4f + iconW + 2f + Mathf.Ceil(amountText.preferredWidth) : 0f;

        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.text = text;
        float textW = Mathf.Ceil(label.preferredWidth);
        float w = Mathf.Clamp(textW + rewardW + PAD * 2, 120f, maxW);
        float textBox = w - PAD * 2 - rewardW;
        int lines = 1;
        if (textW > textBox) { label.horizontalOverflow = HorizontalWrapMode.Wrap; lines = 2; }
        float h = H1 + (lines - 1) * LINE;

        banner.sizeDelta = new Vector2(w, h);
        // text + reward sit together in the middle of the banner
        float used = Mathf.Min(textW, textBox) + rewardW;
        float x0 = Mathf.Round((w - used) * 0.5f);
        PixelUI.Place(label.rectTransform, lines > 1 ? PAD : x0, 4, lines > 1 ? textBox : Mathf.Min(textW, textBox) + 2, 9 + (lines - 1) * LINE);
        if (reward)
        {
            float rx = lines > 1 ? PAD + textBox + 4f : x0 + Mathf.Min(textW, textBox) + 4f;
            icon.rectTransform.sizeDelta = icon.sprite != null ? new Vector2(Px.ArtW(icon.sprite), Px.ArtH(icon.sprite)) : new Vector2(9, 9);
            icon.rectTransform.anchoredPosition = new Vector2(Mathf.Round(rx), -Mathf.Round((h - icon.rectTransform.sizeDelta.y) * 0.5f));
            PixelUI.Place(amountText.rectTransform, Mathf.Round(rx + iconW + 2f), Mathf.Round((h - 9) * 0.5f), 40, 9);
        }
    }
}
