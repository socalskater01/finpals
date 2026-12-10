using System;
using UnityEngine;
using UnityEngine.UI;

// One small pop-up used by the earning features (release a fish, a message in a bottle, the
// tank rating): a title, a few lines of text, an optional reward line and one or two buttons.
// Its own canvas sits above the tank menu (100) and Sheldon (105), below the toasts (110).
public class EconomyDialog : MonoBehaviour
{
    static EconomyDialog instance;
    public static bool IsOpen => instance != null && instance.root != null && instance.root.gameObject.activeSelf;

    Canvas canvas;
    RectTransform root, panel;
    Text title, body, rewardText;
    Image rewardIcon, rewardIcon2;
    Text rewardText2;
    Button primary, secondary;
    Action onPrimary, onSecondary;
    const float W = 248;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; }

    public struct Reward { public int shells, pearls; public Reward(int s, int p) { shells = s; pearls = p; } }

    // primaryLabel null = a single "OK"; secondaryLabel null = no second button.
    public static void Show(string heading, string text, Reward? reward, string primaryLabel, Action primaryAction,
                            string secondaryLabel = null, Action secondaryAction = null, bool primaryGold = true)
    {
        if (instance == null || instance.canvas == null)
        {
            var go = new GameObject("EconomyDialog");
            instance = go.AddComponent<EconomyDialog>();
            instance.Build();
        }
        instance.Open(heading, text, reward, primaryLabel ?? "OK", primaryAction, secondaryLabel, secondaryAction, primaryGold);
    }

    public static void Hide() { if (instance != null && instance.root != null) instance.root.gameObject.SetActive(false); }

    void Build()
    {
        canvas = PixelUI.CreateCanvas("EconomyDialogCanvas", 108);
        canvas.transform.SetParent(transform, false);
        FishCardController.EnsureEventSystem();
        root = TankMenuStyle.Stretch("Root", canvas.transform);
        root.gameObject.AddComponent<Image>().color = FinpalsUITheme.Current.Scrim;
        var outside = root.gameObject.AddComponent<Button>(); outside.transition = Selectable.Transition.None;
        outside.onClick.AddListener(() => Choose(onSecondary));
        var box = PixelUI.Box("Panel", root, 0, 0, W, 120, TankMenuStyle.Navy, TankMenuStyle.Aqua, FinpalsUITheme.BorderRole.Dialog);
        panel = box.rectTransform;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f);
        panel.anchoredPosition = Vector2.zero;
        box.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;      // taps on the panel stay inside
        title = PixelUI.Label("Title", panel, 10, 10, W - 20, 16, "", TankMenuStyle.Text, PixelUI.FONT_BIG, TextAnchor.UpperCenter);
        body = PixelUI.Label("Body", panel, 14, 34, W - 28, 40, "", TankMenuStyle.Text, PixelUI.FONT, TextAnchor.UpperCenter);
        body.horizontalOverflow = HorizontalWrapMode.Wrap;
        rewardIcon = PixelUI.Icon("RewardShell", panel, 0, 0, PixelUI.UISprite("shell"), Color.white);
        rewardText = PixelUI.Label("RewardShells", panel, 0, 0, 40, 9, "", TankMenuStyle.Gold);
        rewardIcon2 = PixelUI.Icon("RewardPearl", panel, 0, 0, PixelUI.UISprite("pearl"), Color.white);
        rewardText2 = PixelUI.Label("RewardPearls", panel, 0, 0, 40, 9, "", TankMenuStyle.Gold);
        primary = TankMenuStyle.Button("Primary", panel, 0, 0, 96, PixelUI.BTN_H, "", () => Choose(onPrimary), positive: true);
        secondary = TankMenuStyle.Button("Secondary", panel, 0, 0, 96, PixelUI.BTN_H, "", () => Choose(onSecondary));
        root.gameObject.SetActive(false);
    }

    void Open(string heading, string text, Reward? reward, string primaryLabel, Action primaryAction,
              string secondaryLabel, Action secondaryAction, bool primaryGold)
    {
        onPrimary = primaryAction; onSecondary = secondaryAction;
        title.text = heading;
        body.text = text;
        float bodyH = Mathf.Max(14, body.preferredHeight);
        PixelUI.Place(body.rectTransform, 14, 34, W - 28, bodyH);
        float y = 34 + bodyH + 8;

        bool hasReward = reward.HasValue && (reward.Value.shells > 0 || reward.Value.pearls > 0);
        foreach (var g in new Graphic[] { rewardIcon, rewardText, rewardIcon2, rewardText2 }) g.gameObject.SetActive(false);
        if (hasReward)
        {
            var r = reward.Value;
            string s = r.shells > 0 ? "+" + r.shells : "", p = r.pearls > 0 ? "+" + r.pearls : "";
            float ws = r.shells > 0 ? 13 + s.Length * 6 : 0, wp = r.pearls > 0 ? 11 + p.Length * 6 : 0;
            float total = ws + wp + (ws > 0 && wp > 0 ? 10 : 0), x = Mathf.Round((W - total) / 2);
            if (r.shells > 0)
            {
                Show(rewardIcon, x, y); Show(rewardText, x + 13, y + 1, s); x += ws + 10;
            }
            if (r.pearls > 0)
            {
                Show(rewardIcon2, x, y + 1); Show(rewardText2, x + 11, y + 1, p);
            }
            y += 18;
        }

        bool two = !string.IsNullOrEmpty(secondaryLabel);
        Label(primary, primaryLabel);
        secondary.gameObject.SetActive(two);
        PixelUI.SetBoxColors(primary.GetComponent<Image>(), FinpalsUITheme.Current.ButtonSecondary, TankMenuStyle.Aqua);
        primary.transform.Find("label").GetComponent<Text>().color = TankMenuStyle.Text;
        GoldPrimaryButton.Apply(primary, primaryGold, FinpalsUITheme.Current.ButtonSecondary, TankMenuStyle.Aqua, TankMenuStyle.Text);
        if (two)
        {
            Label(secondary, secondaryLabel);
            PlaceButton(secondary, W / 2 - 102, y);
            PlaceButton(primary, W / 2 + 6, y);
        }
        else PlaceButton(primary, (W - 96) / 2, y);
        panel.sizeDelta = new Vector2(W, y + PixelUI.BTN_H + 12);
        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
    }

    void Show(Graphic g, float x, float y, string text = null)
    {
        g.gameObject.SetActive(true);
        var rt = g.rectTransform;
        if (g is Text t) { t.text = text; PixelUI.Place(rt, x, y, text.Length * 6 + 4, 9); }
        else PixelUI.Place(rt, x, y, rt.sizeDelta.x, rt.sizeDelta.y);
    }

    static void Label(Button b, string text) => b.transform.Find("label").GetComponent<Text>().text = text;

    static void PlaceButton(Button b, float x, float y)
    {
        var rt = (RectTransform)b.transform;
        PixelUI.Place(rt, x, y, 96, PixelUI.BTN_H);
        rt.pivot = new Vector2(.5f, .5f);
        rt.anchoredPosition += new Vector2(48, -PixelUI.BTN_H * 0.5f);
    }

    void Choose(Action a)
    {
        root.gameObject.SetActive(false);
        a?.Invoke();
    }

    void Update()
    {
        if (root != null && root.gameObject.activeSelf && Input.GetKeyDown(KeyCode.Escape)) Choose(onSecondary);
    }

    void OnDestroy() { if (instance == this) instance = null; }
}
