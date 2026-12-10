using UnityEngine;
using UnityEngine.UI;

// Settings panel (opened from the roster's SETTINGS button): master volume, mute,
// lights Manual/Auto/Clock (real time of day), the light itself ON/OFF (Manual) or the auto lights-out delay (Auto),
// CALM TANK (quiet watching: no speech bubbles, fewer particles, long gaps between events)
// and TITLE SCREEN (saves the tank and dives back out to the title).
// Sea Glass presentation with the original setting callbacks.
public class SettingsUI : MonoBehaviour
{
    const int PW = 300, PH = 272;

    public bool IsOpen { get; private set; }
    public System.Action OnClosed;

    GameObject root;
    Slider volume, delay;
    Text volumeVal, delayVal;
    Toggle mute, calm;
    Image manualBtn, autoBtn, clockBtn;
    Text manualLbl, autoLbl, clockLbl;
    GameObject delayRow, lightRow, clockRow;
    Image onBtn, offBtn;
    Text onLbl, offLbl;

    void Start() { if (root == null) Build(); root.SetActive(IsOpen); }

    public void Open()
    {
        GameSettings.EnsureLoaded();
        if (root == null) Build();
        Refresh();
        root.SetActive(true);
        IsOpen = true;
    }

    public void Close()
    {
        IsOpen = false;
        if (root != null) root.SetActive(false);
        OnClosed?.Invoke();
    }

    void Build()
    {
        root = new GameObject("Settings", typeof(RectTransform));
        root.transform.SetParent(transform, false);
        var rrt = (RectTransform)root.transform;
        rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one; rrt.offsetMin = rrt.offsetMax = Vector2.zero;
        root.AddComponent<Image>().color = FinpalsUITheme.Current.Scrim;
        var box = PixelUI.Box("Panel", root.transform, 0, 0, PW, PH, PixelUI.BG, PixelUI.LINE);
        var prt = box.rectTransform;
        prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(.5f, .5f); prt.anchoredPosition = Vector2.zero;
        var p = prt.transform;
        PixelUI.Label("title", p, 0, 10, PW, 16, "SETTINGS", PixelUI.TEXT, PixelUI.FONT_BIG, TextAnchor.UpperCenter);
        // one grid: equal rows (RH tall, RG apart), labels centred in each row, every control
        // starting on the same column (CX), segment buttons all the same width
        var card = FinpalsUITheme.Current.BackgroundCard;
        float Row(int i) => 34 + i * (RH + RG);
        float LabelY(float ry) => ry + (RH - 9) * 0.5f;
        float CtlY(float ry, float ch) => ry + Mathf.Round((RH - ch) * 0.5f);
        float r0 = Row(0), r1 = Row(1), r2 = Row(2), r3 = Row(3), r4 = Row(4);
        PixelUI.Box("VolumeRow", p, 10, r0, PW - 20, RH, card, PixelUI.LINE_DIM);
        PixelUI.Box("MuteRow", p, 10, r1, PW - 20, RH, card, PixelUI.LINE_DIM);
        PixelUI.Box("LightsRow", p, 10, r2, PW - 20, RH, card, PixelUI.LINE_DIM);
        PixelUI.Label("vl", p, 22, LabelY(r0), 78, 9, "VOLUME", PixelUI.TEXT);
        volume = MakeSlider(p, CX, CtlY(r0, 24), 136, 0f, 1f, v => { GameSettings.MasterVolume = v; GameSettings.Changed(); volumeVal.text = Mathf.RoundToInt(v * 100) + "%"; });
        volumeVal = PixelUI.Label("vv", p, PW - 52, LabelY(r0), 32, 9, "", PixelUI.MUTED, PixelUI.FONT, TextAnchor.MiddleRight);
        PixelUI.Label("ml", p, 22, LabelY(r1), 78, 9, "MUTE", PixelUI.TEXT);
        mute = MakeToggle(p, CX, CtlY(r1, 22), on => { GameSettings.Muted = on; GameSettings.Changed(); });
        PixelUI.Label("ll", p, 22, LabelY(r2), 78, 9, "LIGHTS", PixelUI.TEXT);
        var mb = PixelUI.Button("Manual", p, Seg(0), CtlY(r2, BH), SW, BH, "MANUAL", () => { GameSettings.LightsAuto = false; GameSettings.LightsClock = false; GameSettings.Changed(); Refresh(); });
        var ab = PixelUI.Button("Auto", p, Seg(1), CtlY(r2, BH), SW, BH, "AUTO", () => { GameSettings.LightsAuto = true; GameSettings.LightsClock = false; GameSettings.Changed(); Refresh(); });
        var cb = PixelUI.Button("Clock", p, Seg(2), CtlY(r2, BH), SW, BH, "CLOCK", () => { GameSettings.LightsClock = true; GameSettings.LightsAuto = false; GameSettings.Changed(); Refresh(); });
        manualBtn = mb.GetComponent<Image>(); autoBtn = ab.GetComponent<Image>(); clockBtn = cb.GetComponent<Image>();
        manualLbl = mb.transform.Find("label").GetComponent<Text>(); autoLbl = ab.transform.Find("label").GetComponent<Text>(); clockLbl = cb.transform.Find("label").GetComponent<Text>();
        clockRow = PixelUI.Rect("ClockRow", p, 0, 0, PW, PH).gameObject;
        PixelUI.Box("Row", clockRow.transform, 10, r3, PW - 20, RH, card, PixelUI.LINE_DIM);
        PixelUI.Label("ck", clockRow.transform, 10, r3 + RH * 0.5f - 11, PW - 20, 9, "FOLLOWS THE REAL TIME OF DAY", PixelUI.TEXT, PixelUI.FONT, TextAnchor.MiddleCenter);
        PixelUI.Label("ck2", clockRow.transform, 10, r3 + RH * 0.5f + 2, PW - 20, 9, "DIMS IN THE EVENING, DARK AT NIGHT", PixelUI.MUTED, PixelUI.FONT, TextAnchor.MiddleCenter);
        lightRow = PixelUI.Rect("LightRow", p, 0, 0, PW, PH).gameObject;
        PixelUI.Box("Row", lightRow.transform, 10, r3, PW - 20, RH, card, PixelUI.LINE_DIM);
        PixelUI.Label("lsw", lightRow.transform, 22, LabelY(r3), 78, 9, "LIGHT", PixelUI.TEXT);
        var onB = PixelUI.Button("On", lightRow.transform, Seg(0), CtlY(r3, BH), SW, BH, "ON", () => SetLight(true));
        var offB = PixelUI.Button("Off", lightRow.transform, Seg(1), CtlY(r3, BH), SW, BH, "OFF", () => SetLight(false));
        onBtn = onB.GetComponent<Image>(); offBtn = offB.GetComponent<Image>();
        onLbl = onB.transform.Find("label").GetComponent<Text>(); offLbl = offB.transform.Find("label").GetComponent<Text>();
        delayRow = PixelUI.Rect("DelayRow", p, 0, 0, PW, PH).gameObject;
        PixelUI.Box("Row", delayRow.transform, 10, r3, PW - 20, RH, card, PixelUI.LINE_DIM);
        PixelUI.Label("dl", delayRow.transform, 22, LabelY(r3), 78, 9, "AUTO OFF", PixelUI.TEXT);
        delay = MakeSlider(delayRow.transform, CX, CtlY(r3, 24), 136, 5f, 120f, v => { GameSettings.AutoDelay = Mathf.Round(v); GameSettings.Changed(); delayVal.text = Mathf.RoundToInt(GameSettings.AutoDelay) + "S"; });
        delayVal = PixelUI.Label("dv", delayRow.transform, PW - 52, LabelY(r3), 32, 9, "", PixelUI.MUTED, PixelUI.FONT, TextAnchor.MiddleRight);
        PixelUI.Box("CalmRow", p, 10, r4, PW - 20, RH, card, PixelUI.LINE_DIM);
        PixelUI.Label("cl", p, 22, LabelY(r4), 84, 9, "CALM TANK", PixelUI.TEXT);
        calm = MakeToggle(p, CX, CtlY(r4, 22), on => { GameSettings.CalmTank = on; GameSettings.Changed(); });
        PixelUI.Label("ch", p, CX + 30, LabelY(r4), 150, 9, "QUIET, FOR WATCHING", PixelUI.MUTED);
        float by = PH - 34;
        PixelUI.Button("Title", p, 18, by + 1, 116, PixelUI.BTN_H, "TITLE SCREEN", ToTitle);
        PixelUI.Button("Back", p, PW - 18 - 116, by + 1, 116, PixelUI.BTN_H, "BACK", Close);
    }

    // The title screen has no "back to title": hide that button and centre BACK on its own.
    public void HideTitleButton()
    {
        var panel = transform.Find("Settings/Panel");
        if (panel == null) return;
        var t = panel.Find("Title"); if (t != null) t.gameObject.SetActive(false);
        var b = panel.Find("Back") as RectTransform;
        if (b != null) b.anchoredPosition = new Vector2((PW - b.sizeDelta.x) * 0.5f, b.anchoredPosition.y);
    }

    const float RH = 34, RG = 6, CX = 104, BH = 24, SW = 56, SG = 4;
    static float Seg(int i) => CX + i * (SW + SG);

    void Refresh()
    {
        volume.SetValueWithoutNotify(GameSettings.MasterVolume);
        volumeVal.text = Mathf.RoundToInt(GameSettings.MasterVolume * 100) + "%";
        mute.SetIsOnWithoutNotify(GameSettings.Muted);
        calm.SetIsOnWithoutNotify(GameSettings.CalmTank);
        delay.SetValueWithoutNotify(GameSettings.AutoDelay);
        delayVal.text = Mathf.RoundToInt(GameSettings.AutoDelay) + "S";
        bool clock = GameSettings.LightsClock;
        delayRow.SetActive(GameSettings.LightsAuto && !clock);
        lightRow.SetActive(!GameSettings.LightsAuto && !clock);
        clockRow.SetActive(clock);
        Select(manualBtn, manualLbl, !GameSettings.LightsAuto && !clock);
        Select(autoBtn, autoLbl, GameSettings.LightsAuto && !clock);
        Select(clockBtn, clockLbl, clock);
        var env = TankEnvironment.Instance;
        bool on = env == null || env.LightOn;
        Select(onBtn, onLbl, on);
        Select(offBtn, offLbl, !on);
    }

    // back to the FINPALS title screen (your tank is saved first, so CONTINUE picks it up)
    void ToTitle()
    {
        TankSave.Save();
        GameData.Clear();
        BubbleWipe.LoadScene("Hatchery");
    }

    void SetLight(bool on)
    {
        var env = TankEnvironment.Instance;
        if (env != null) { env.MarkPlayerActive(); env.SetLight(on); }
        Refresh();
    }

    // Shared selected mint / unselected teal presentation.
    static void Select(Image box, Text lbl, bool on)
    {
        SeaGlassUI.Tab(box, lbl, on);
    }

    // Rounded track and a taller thumb, with a comfortable drag target.
    static Slider MakeSlider(Transform parent, float x, float y, float w, float min, float max, System.Action<float> onChange)
    {
        var rt = PixelUI.Rect("Slider", parent, x, y, w, 24);
        var s = rt.gameObject.AddComponent<Slider>();
        SeaGlassUI.Fill("track", rt, 0, 9, w, 6, PixelUI.SEG_OFF, 3, true);
        var fillArea = PixelUI.Rect("FillArea", rt, 0, 9, w, 6);
        var fill = SeaGlassUI.Fill("Fill", fillArea, 0, 0, 0, 6, PixelUI.LINE, 3);
        var fr = fill.rectTransform; fr.anchorMin = new Vector2(0, 0); fr.anchorMax = new Vector2(0, 1); fr.pivot = new Vector2(0, 0.5f); fr.sizeDelta = Vector2.zero;
        var handleArea = PixelUI.Rect("HandleArea", rt, 1, 0, w - 2, 24);
        var handle = SeaGlassUI.Fill("Handle", handleArea, 0, 0, 6, 24, PixelUI.TEXT, 3, true);
        var hr = handle.rectTransform; hr.anchorMin = new Vector2(0, 0); hr.anchorMax = new Vector2(0, 1); hr.pivot = new Vector2(0.5f, 0.5f); hr.sizeDelta = new Vector2(6, 0);
        s.fillRect = fr; s.handleRect = hr; s.targetGraphic = handle;
        s.direction = Slider.Direction.LeftToRight;
        s.minValue = min; s.maxValue = max;
        s.onValueChanged.AddListener(v => onChange(v));
        return s;
    }

    // Rounded toggle with the same setting and sound callbacks.
    static Toggle MakeToggle(Transform parent, float x, float y, System.Action<bool> onChange)
    {
        var box = PixelUI.Box("Toggle", parent, x, y, 22, 22, PixelUI.BG_BTN, PixelUI.LINE);
        var check = SeaGlassUI.Fill("check", box.transform, 5, 5, 12, 12, PixelUI.LINE, 3);
        var t = box.gameObject.AddComponent<Toggle>();
        t.targetGraphic = box; t.graphic = check;
        t.onValueChanged.AddListener(v => { AudioManager.Instance?.PlayButton(); onChange(v); });
        return t;
    }
}
