using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class SeaGlassVerification
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    [MenuItem("Tools/Tiny Tides/Verify Sea Glass")]
    public static void Menu() { Debug.Log(Run()); }
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) throw new Exception("Run in Edit mode.");
        var original = SceneManager.GetActiveScene(); bool dirty = original.isDirty;
        string save = PlayerPrefs.GetString("pf_tank_v1", ""); int shells = Wallet.Shells, pearls = Wallet.Pearls;
        var audioField = typeof(AudioManager).GetField("<Instance>k__BackingField", BindingFlags.NonPublic | BindingFlags.Static);
        object audio = audioField.GetValue(null);
        var temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive); SceneManager.SetActiveScene(temp);
        int passed = 0;
        Action<bool, string> check = (ok, label) => { if (!ok) throw new Exception("Sea Glass: " + label); passed++; };
        try
        {
            audioField.SetValue(null, null);
            new GameObject("Camera").AddComponent<Camera>(); new GameObject("Light").AddComponent<Light>().type = LightType.Directional;
            var theme = FinpalsUITheme.Current;
            check(AssetDatabase.Contains(theme), "shared theme is a saved asset");
            check(PixelUI.BG == theme.BackgroundPanel && TankMenuStyle.Row == theme.BackgroundCard, "legacy helper aliases use theme");
            check(Contrast(theme.TextPrimary, theme.BackgroundCard) >= 4.5f, "primary contrast");
            check(Contrast(theme.TextMuted, theme.BackgroundCard) >= 4.5f, "muted small text contrast");
            var canvas = PixelUI.CreateCanvas("Theme fixture", 100);
            var panel = PixelUI.Box("Panel", canvas.transform, 0, 0, 308, 168, PixelUI.BG, PixelUI.LINE);
            var graphic = panel.GetComponent<SeaGlassPanel>().Background;
            var populate = typeof(SeaGlassGraphic).GetMethod("OnPopulateMesh", Private, null, new[] { typeof(VertexHelper) }, null);
            foreach (var size in new[] { new Vector2(308,168), new Vector2(568,330), new Vector2(104,24), new Vector2(4,8), new Vector2(0,8) })
            {
                panel.rectTransform.sizeDelta = size; Canvas.ForceUpdateCanvases();
                using (var vertices = new VertexHelper())
                {
                    populate.Invoke(graphic, new object[] { vertices });
                    var mesh = new Mesh();
                    try
                    {
                        vertices.FillMesh(mesh);
                        check(mesh.vertices.All(v => !float.IsNaN(v.x) && !float.IsNaN(v.y)), "finite rounded geometry " + size);
                        check(size.x == 0 || mesh.vertexCount > 20, "curved geometry " + size);
                        if (size.x > 0) check(mesh.bounds.size.x <= graphic.rectTransform.rect.width + 2, "corners stay at resized bounds " + size);
                    }
                    finally { Object.DestroyImmediate(mesh); }
                }
            }
            var tab = TankMenuStyle.Button("Tab", canvas.transform, 0, 0, 100, 24, "TAB", null);
            TankMenuStyle.Tab(tab, true);
            check(tab.GetComponent<SeaGlassPanel>().Background.color == theme.BackgroundSelected && tab.GetComponentInChildren<Text>().color == theme.TextPrimary,
                "shared selected tab appearance");
            check(tab.GetComponents<MenuButtonFeedback>().Length == 1, "one feedback component");
            var small = TankMenuStyle.Button("Small", canvas.transform, 0, 0, 50, 11, "BACK", null);
            Canvas.ForceUpdateCanvases();
            check(small.GetComponentsInChildren<Transform>().Count(t => t.name == "TouchArea") == 1, "one shared touch target");
            check(((RectTransform)small.transform.Find("TouchArea")).rect.height >= theme.MinimumTouchHeight, "small buttons retain minimum touch height");
            check(Contrast(theme.GoldText, theme.GoldLower) >= 4.5f, "gold action text contrast at darkest unpressed tone");
            int clicks = 0;
            var action = TankMenuStyle.Button("Purchase", canvas.transform, 0, 0, 104, 26, "BUY", () => clicks++);
            GoldPrimaryButton.Apply(action, true, theme.ButtonDisabled, theme.BorderMuted, theme.TextMuted);
            var gold = action.GetComponent<GoldPrimaryButton>();
            var goldPanel = action.GetComponent<SeaGlassPanel>();
            check(gold.IsPrimary && goldPanel.Background.color == theme.ButtonPrimary, "primary is warm gold");
            var press = new UnityEngine.EventSystems.PointerEventData(null) { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left };
            gold.OnPointerDown(press);
            check(goldPanel.Background.color == theme.GoldPressed && clicks == 0, "press is presentation only");
            gold.OnPointerExit(press);
            check(goldPanel.Background.color == theme.ButtonPrimary, "exit restores unpressed gold");
            action.interactable = false;
            GoldPrimaryButton.Apply(action, false, theme.ButtonDisabled, theme.BorderMuted, theme.TextMuted);
            check(!action.interactable && !gold.IsPrimary && goldPanel.Background.color == theme.ButtonDisabled, "unavailable retains behavior and subdued teal");
            gold.OnPointerDown(press);
            check(goldPanel.Background.color == theme.ButtonDisabled, "disabled press does not turn gold");
            action.interactable = true;
            GoldPrimaryButton.Apply(action, true, theme.ButtonDisabled, theme.BorderMuted, theme.TextMuted);
            gold.OnPointerDown(press); typeof(GoldPrimaryButton).GetMethod("OnDisable", Private).Invoke(gold, null);
            check(goldPanel.Background.color == theme.ButtonPrimary, "closing clears gold depression");
            action.onClick.Invoke(); check(clicks == 1, "existing callback stays attached exactly once");
            int actionObjects = action.GetComponentsInChildren<Transform>(true).Length;
            for (int i = 0; i < 50; i++) GoldPrimaryButton.Apply(action, true, theme.ButtonDisabled, theme.BorderMuted, theme.TextMuted);
            check(action.GetComponentsInChildren<Transform>(true).Length == actionObjects, "refresh reuses button layers");
            var water = MenuAquariumLight.Create(canvas.transform);
            var water2 = MenuAquariumLight.Create(canvas.transform);
            var light = water.GetComponent<RawImage>();
            check(light.texture == water2.GetComponent<RawImage>().texture, "menu hosts share one light texture");
            check(light.material == water2.GetComponent<RawImage>().material && !light.raycastTarget, "shared material and no blocked input");
            check(light.color.a >= .03f && light.color.a <= .08f, "restrained light opacity");
            check(water.GetComponent<Canvas>() != null && water.GetComponent<GraphicRaycaster>() == null, "isolated four-vertex canvas without raycaster");
            var advance = (Action<float>)Delegate.CreateDelegate(typeof(Action<float>), water, typeof(MenuAquariumLight).GetMethod("Advance", Private));
            var initialUV = light.uvRect;
            advance(9); check(light.uvRect != initialUV, "light moves at half cycle");
            advance(9); check(light.uvRect == initialUV, "seamless 18 second UV cycle");
            advance(.01f); long allocated = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) advance(.016f);
            check(GC.GetAllocatedBytesForCurrentThread() == allocated, "no managed allocations in backdrop advancement");
            water.MotionEnabled = false;
            initialUV = light.uvRect;
            typeof(MenuAquariumLight).GetMethod("Update", Private).Invoke(water, null);
            check(!light.enabled && light.uvRect == initialUV, "reduced-motion hook stops and hides light");
            water.MotionEnabled = true; water.gameObject.SetActive(false);
            check(!water.isActiveAndEnabled, "hidden menu stops backdrop Update");
            var fish = new GameObject("Memory fixture").AddComponent<FishState>(); fish.fishName = "test fish";
            var memory = fish.gameObject.AddComponent<FishMemoryComponent>(); var store = new FishMemoryStore();
            typeof(FishMemoryComponent).GetField("memories", Private).SetValue(memory, store);
            var ui = PixelUI.Rect("Details", canvas.transform, 0, 0, 548, 278).gameObject.AddComponent<FishDetailsUI>();
            string state = JsonUtility.ToJson(fish);
            for (int count = 0; count <= 3; count++)
            {
                if (count > 0) store.Add(new FishMemory { memoryId = "fixture-" + count, eventId = "event-" + count,
                    subjectFishId = "owner", type = FishMemoryType.FedByPlayer, importance = 3, recallCount = count, lastRecalledUnixMs = 123 });
                string memoriesBefore = JsonUtility.ToJson(new FishExperienceSave { memories = store.Export() });
                ui.Open(fish); ui.OpenStat(FishDetailStat.Trust); ui.OpenMemories();
                check(ui.MemoryCount == count && ui.HasMemoriesOpen && !ui.HasInfoOpen, "count and exclusive popup " + count);
                check(ui.GetComponentsInChildren<TMPro.TMP_Text>().Any(t => t.text == "MEMORIES (" + count + ")"), "authoritative count label without arrow");
                check(ui.GetComponentInChildren<SeaGlassDialog>().Summary.text.StartsWith("Test fish has " + count), "personal count summary");
                check(memoriesBefore == JsonUtility.ToJson(new FishExperienceSave { memories = store.Export() }), "inspection never counts as recall");
                check(state == JsonUtility.ToJson(fish), "viewing memories changes no state");
                check(!ui.GetComponentsInChildren<TMPro.TMP_Text>().Any(t => t.text.Contains("fixture-") || t.text.Contains("FedByPlayer") || t.text.Contains("123")), "no raw data exposed");
                ui.OpenStat(FishDetailStat.Social); check(ui.HasInfoOpen && !ui.HasMemoriesOpen, "opening stat closes memory panel");
                ui.Close(); check(!ui.HasInfoOpen && !ui.HasMemoriesOpen, "close clears transient panels");
            }
            ui.Open(fish); int objects = ui.GetComponentsInChildren<Transform>(true).Length;
            var classic = FinpalsUITheme.Current;
            check(AssetDatabase.GetAssetPath(classic).EndsWith("DeepAquariumTheme.asset"), "Deep Aquarium palette is saved");
            check(classic == theme && FinpalsUITheme.Current == theme, "Details shares the global Deep Aquarium palette");
            check(Contrast(classic.TextPrimary, classic.BackgroundRaised) >= 4.5f && Contrast(classic.TextMuted, classic.BackgroundRaised) >= 4.5f,
                "Classic cream and secondary text retain contrast");
            check(ui.GetComponentsInChildren<SeaGlassStatBar>().Select(b => b.Fill.color).Distinct().Count() == 7,
                "Classic stat accents are individually distinguishable");
            var memoryButton = ui.GetComponentsInChildren<Button>().Single(b => b.name == "Memories");
            check(memoryButton.transform.Find("EdgeGlow") == null && memoryButton.transform.Find("PearlGlow") != null,
                "memory glow is confined to icon");
            check(ui.GetComponentsInChildren<Button>().All(b => b.GetComponent<GoldPrimaryButton>() == null), "Details navigation has no primary gold actions");
            var name = ui.GetComponentsInChildren<TMPro.TMP_Text>().Single(t => t.name == "FishName");
            check(name.fontSize > PixelUI.FONT, "fish name has primary type hierarchy");
            check(name.font.sourceFontFile == FinpalsTypography.Body, "readable SDF fish name font");
            check(!ui.GetComponentsInChildren<Transform>(true).Any(t => t.name == "PortraitHalo" || t.name == "Portrait"), "no portrait background");
            check(ui.GetComponentInChildren<FishDetailsPreview>() != null, "visual-only animated preview");
            var statBar = ui.GetComponentsInChildren<SeaGlassStatBar>().First();
            var pointer = new UnityEngine.EventSystems.PointerEventData(null) { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left };
            var statPanel = statBar.GetComponent<SeaGlassPanel>();
            statBar.OnPointerEnter(pointer); check(statPanel.Border.color.a > 0, "hover emphasizes stat target");
            float hoverAlpha = statPanel.Border.color.a;
            statBar.OnPointerDown(pointer); check(statPanel.Border.color.a > hoverAlpha, "press increases emphasis");
            statBar.OnPointerExit(pointer); check(statPanel.Border.color.a == 0, "exit clears transient emphasis");
            // Edit-mode fixtures do not dispatch MonoBehaviour.OnDisable. Exercise that
            // lifecycle explicitly here; real close/reopen is also checked in Play mode.
            statBar.OnPointerDown(pointer);
            typeof(SeaGlassStatBar).GetMethod("OnDisable", Private).Invoke(statBar, null);
            check(statPanel.Border.color.a == 0, "disable clears pressed presentation");
            for (int i = 0; i < 20; i++) { ui.RefreshNow(); ui.OpenMemories(); ui.CloseMemories(); }
            check(objects == ui.GetComponentsInChildren<Transform>(true).Length, "reopening reuses hierarchy");
            check(!ui.GetComponentsInChildren<Transform>(true).Any(t => t.name == "InnerHighlight" || t.name == "StatAccent" || t.name == "FillHighlight"), "no decorative top stripes");
            check(PlayerPrefs.GetString("pf_tank_v1", "") == save, "tank save unchanged");
            check(Wallet.Shells == shells && Wallet.Pearls == pearls, "currency unchanged");
        }
        finally
        {
            EditorSceneManager.CloseScene(temp, true); SceneManager.SetActiveScene(original); audioField.SetValue(null, audio);
        }
        check(original.isDirty == dirty, "original scene unchanged");
        return "PASS: " + passed + " Sea Glass checks; geometry, contrast, real counts, no recalls/state/save writes.";
    }

    public static string Inspect(Transform root)
    {
        Canvas.ForceUpdateCanvases(); int labels = 0;
        foreach (var text in root.GetComponentsInChildren<TMPro.TMP_Text>())
        {
            text.ForceMeshUpdate();
            if (text.isTextOverflowing) throw new Exception("TMP text overflow: " + text.name);
            if (text.GetComponentInParent<FishDetailsUI>() != null && !string.IsNullOrEmpty(text.text))
            {
                // Overflow mode intentionally permits antialiasing outside the mesh;
                // also check layout metrics so label/bar crowding cannot pass unnoticed.
                if (text.textWrappingMode == TMPro.TextWrappingModes.NoWrap
                    && text.preferredWidth > text.rectTransform.rect.width + .5f)
                    throw new Exception("TMP label too wide: " + text.name);
                if (text.preferredHeight > text.rectTransform.rect.height + .5f)
                    throw new Exception("TMP label too tall: " + text.name);
            }
            labels++;
        }
        foreach (var text in root.GetComponentsInChildren<Text>())
        {
            if (string.IsNullOrEmpty(text.text)) continue;
            if (text.horizontalOverflow == HorizontalWrapMode.Overflow && text.preferredWidth > text.rectTransform.rect.width + 1)
                throw new Exception("Text too wide: " + text.name + " / " + text.text);
            if (text.preferredHeight > text.rectTransform.rect.height + 2)
                throw new Exception("Text too tall: " + text.name + " / " + text.text);
            labels++;
        }
        var controls = root.GetComponentsInChildren<Button>().Where(b => b.name != "Backdrop" && b.name != "StatInfoLayer"
            && b.name != "MemoriesPopup" && b.GetComponent<SeaGlassDialog>() == null && b.GetComponentsInChildren<Button>().Length == 1).ToArray();
        for (int i = 0; i < controls.Length; i++)
        {
            var r = Bounds((RectTransform)controls[i].transform);
            bool scrolled = controls[i].GetComponentInParent<ScrollRect>() != null;
            if (!scrolled && (r.xMin < Screen.safeArea.xMin || r.xMax > Screen.safeArea.xMax || r.yMin < Screen.safeArea.yMin || r.yMax > Screen.safeArea.yMax))
                throw new Exception("Control outside safe area: " + controls[i].name);
            for (int j = i + 1; j < controls.Length; j++)
                if (controls[i].transform.parent == controls[j].transform.parent && r.Overlaps(Bounds((RectTransform)controls[j].transform)))
                    throw new Exception("Overlapping controls: " + controls[i].name + " / " + controls[j].name);
        }
        return Screen.width + "x" + Screen.height + ": " + labels + " labels / " + controls.Length + " controls / " + root.GetComponentsInChildren<SeaGlassPanel>().Length + " rounded panels fit";
    }
    static Rect Bounds(RectTransform rect) { var corners = new Vector3[4]; rect.GetWorldCorners(corners); return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y); }
    static float Contrast(Color a, Color b) => (Mathf.Max(Luma(a), Luma(b)) + .05f) / (Mathf.Min(Luma(a), Luma(b)) + .05f);
    static float Luma(Color c) => .2126f * Linear(c.r) + .7152f * Linear(c.g) + .0722f * Linear(c.b);
    static float Linear(float value) => value <= .04045f ? value / 12.92f : Mathf.Pow((value + .055f) / 1.055f, 2.4f);
}
