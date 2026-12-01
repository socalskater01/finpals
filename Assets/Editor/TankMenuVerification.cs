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

// Isolated menu checks: temporary scene, synthetic fish, unique test catalog IDs,
// preference/listener restoration in finally. Never calls TankSave.Save.
public static class TankMenuVerification
{
    const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
    const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly string[] StringKeys = { "pf_tasks_day", "pf_tasks_ids", "pf_streak_last", "pf_tasks_bonus",
        "pf_tasks_fish0", "pf_tasks_fish1", "pf_tasks_fish2", "pf_aura_active" };
    static readonly string[] IntKeys = { "pf_tasks_version", "pf_streak", "pf_shells", "pf_pearls",
        "pf_tasks_p0", "pf_tasks_p1", "pf_tasks_p2", "pf_tasks_target0", "pf_tasks_target1", "pf_tasks_target2" };

    [MenuItem("Tools/Tiny Tides/Verify Tank Menu")]
    public static void Menu() { Debug.Log(Run()); }

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("Run in Edit mode after compilation.");
        string save = PlayerPrefs.GetString("pf_tank_v1", "");
        var original = SceneManager.GetActiveScene(); bool dirty = original.isDirty;
        var random = UnityEngine.Random.state;
        var fish = FishController.All.ToArray();
        var has = StringKeys.Concat(IntKeys).ToDictionary(k => k, PlayerPrefs.HasKey);
        var strings = StringKeys.ToDictionary(k => k, k => PlayerPrefs.GetString(k, ""));
        var ints = IntKeys.ToDictionary(k => k, k => PlayerPrefs.GetInt(k, 0));
        var fields = new[] { "current", "loadedDay", "Changed", "TaskDone", "AllDone" }
            .Select(n => typeof(DailyTasks).GetField(n, Static)).ToList();
        fields.Add(typeof(Wallet).GetField("Changed", Static));
        foreach (var type in new[] { typeof(AudioManager), typeof(CurrencyManager), typeof(DecorationManager),
            typeof(WaterEffectManager), typeof(FishShop), typeof(CritterManager), typeof(TankEnvironment) })
            fields.Add(type.GetField("<Instance>k__BackingField", Static));
        var values = fields.Select(f => f.GetValue(null)).ToArray();
        var temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(temp);
        string decoId = "ui_verify_" + Guid.NewGuid().ToString("N"), auraId = "ui_verify_" + Guid.NewGuid().ToString("N");
        var testKeys = new[] { "pf_deco_" + decoId + "_owned", "pf_deco_" + decoId + "_placed", "pf_aura_" + auraId + "_owned" };
        int passed = 0;
        Action<bool, string> check = (ok, label) => { if (!ok) throw new Exception("Tank menu: " + label); passed++; };
        try
        {
            foreach (var field in fields) field.SetValue(null, null);
            FishController.All.Clear();
            PlayerPrefs.SetInt("pf_shells", 1000); PlayerPrefs.SetInt("pf_pearls", 20);
            PlayerPrefs.SetString("pf_tasks_day", DailyTasks.Day);
            PlayerPrefs.SetString("pf_tasks_ids", "feed_fish,tank_check,check_fish"); PlayerPrefs.SetInt("pf_tasks_version", 2);
            for (int i = 0; i < 3; i++) { PlayerPrefs.SetInt("pf_tasks_p" + i, 0); PlayerPrefs.SetInt("pf_tasks_target" + i, 3); }
            var camera = new GameObject("Verification Camera").AddComponent<Camera>();
            camera.tag = "MainCamera"; camera.orthographic = true; camera.orthographicSize = 5;
            for (int i = 0; i < 13; i++)
            {
                var f = new GameObject("UI fixture " + i).AddComponent<FishController>();
                var state = f.GetComponent<FishState>(); state.fishName = "fish " + i;
                typeof(FishController).GetField("<State>k__BackingField", Instance).SetValue(f, state);
                FishController.All.Add(f);
            }
            var dm = new GameObject("Decor fixture").AddComponent<DecorationManager>();
            SetSingleton(typeof(DecorationManager), dm);
            var decor = new GameObject("Decor catalog fixture").AddComponent<Decoration>();
            decor.id = decoId; decor.displayName = "Test decor"; decor.shellCost = 150; decor.pearlCost = 1; dm.catalog.Add(decor);
            var wm = new GameObject("Aura fixture").AddComponent<WaterEffectManager>(); SetSingleton(typeof(WaterEffectManager), wm);
            var aura = new GameObject("Aura catalog fixture").AddComponent<WaterEffect>();
            aura.id = auraId; aura.displayName = "Test aura"; aura.shellCost = 100; aura.pearlCost = 2; wm.catalog.Add(aura);
            var fs = new GameObject("Fish shop fixture").AddComponent<FishShop>(); SetSingleton(typeof(FishShop), fs);
            var canvas = PixelUI.CreateCanvas("Verification Menu", 100);
            var shell = TankMenuShell.Layer<TankMenuShell>(canvas.transform, "Menu");
            shell.Open(TankMenuShell.Page.Fish, FishController.All[12].State);
            check(shell.IsOpen && shell.Roster.RowCount == 13, "all thirteen fish represented");
            check(shell.Roster.SelectedFish == FishController.All[12].State, "focus individual at end of roster");
            check(shell.Roster.GetComponentInChildren<TankMenuScroll>().Content.anchoredPosition.y > 0, "focus scrolls into view");
            check(TankMenuStyle.PopulationLabel(13, 5) == "13 FISH", "legacy over-cap count");
            check(TankMenuStyle.PopulationLabel(4, 5) == "4 / 5 FISH", "within-cap count");
            FishState picked = null; shell.OnPickFish = s => picked = s;
            Click(shell.Roster.transform, "FishRow12");
            check(picked == FishController.All[12].State && shell.IsOpen && shell.CurrentPage == TankMenuShell.Page.Details
                && shell.Details.Target == picked, "roster selection opens individual Details");
            shell.BackFromDetails();
            check(shell.CurrentPage == TankMenuShell.Page.Fish && shell.Roster.SelectedFish == picked, "Details Back restores focused roster");
            shell.Open();
            check(shell.Roster.SelectedFish == picked, "selection survives close/reopen");
            Click(shell.transform, "TabShop");
            check(shell.CurrentPage == TankMenuShell.Page.Shop && shell.Shop.IsOpen, "Shop tab navigation");
            var nav = shell.transform.Find("Panel");
            check(nav.Find("TabUpgrades") == null && shell.transform.Find("Panel/Pages/Upgrades") == null,
                "standalone Upgrades navigation and page removed");
            check(new[] { "TabFish", "TabShop", "TabTasks", "Settings", "Close" }
                .All(n => !nav.Find(n).gameObject.activeSelf), "Shop hides unrelated navigation and redundant Close");
            check(nav.Find("ShopBack").gameObject.activeInHierarchy, "Shop has one visible Back control");
            Click(shell.transform, "ShopBack");
            check(shell.CurrentPage == TankMenuShell.Page.Fish && shell.Roster.SelectedFish == picked,
                "Shop Back restores Fish selection");
            foreach (var origin in new[] { TankMenuShell.Page.Tasks })
            {
                shell.SelectPage(origin); shell.SelectPage(TankMenuShell.Page.Shop);
                shell.SelectPage(TankMenuShell.Page.Shop); // selecting a subview must not replace the origin
                Click(shell.transform, "ShopBack");
                check(shell.CurrentPage == origin, "Shop Back restores " + origin);
            }
            shell.CloseImmediately(); shell.Open(TankMenuShell.Page.Shop);
            Click(shell.transform, "ShopBack");
            check(shell.IsOpen && shell.CurrentPage == TankMenuShell.Page.Tasks, "direct Shop entry returns to previous Tank menu");
            shell.Open(TankMenuShell.Page.Fish, picked); Click(shell.transform, "TabShop");
            Click(shell.Shop.transform, "TabFISH");
            check(shell.Shop.GetComponentsInChildren<Text>().Count(t => t.name == "Name") == fs.Catalog.Count, "only common species catalog exposed");
            check(shell.Shop.GetComponentsInChildren<ShopItemCard>().All(c => !c.IsRare), "gift-only fish not revealed in Shop");
            check(shell.Shop.GetComponentsInChildren<Text>().Where(t => t.name == "State").All(t => t.text.StartsWith("COMMON /")),
                "rarity sourced from authoritative common species registry");
            Click(shell.Shop.transform, "TabTANK");
            check(shell.Shop.CardCount == dm.catalog.Count + wm.catalog.Count, "Tank retains every old upgrade");
            check(shell.Shop.GetComponentsInChildren<ShopItemCard>().Select(c => c.Item).Contains(aura)
                && shell.Shop.GetComponentsInChildren<ShopItemCard>().Select(c => c.Item).Contains(decor), "Tank includes both original backends");
            check(shell.Shop.ColumnCount == 1, "Tank uses larger full-width cards");
            var auraCard = shell.Shop.GetComponentsInChildren<ShopItemCard>().First(c => c.Item == aura);
            auraCard.Action.onClick.Invoke();
            check(shell.Shop.HasModalOpen, "unowned aura opens confirm without buying");
            check(Wallet.Shells == 1000 && Wallet.Pearls == 20 && !wm.Owned(aura), "inspection cannot spend");
            var confirm = shell.transform.GetComponentsInChildren<Button>().First(b => b.name == "Unlock");
            confirm.onClick.Invoke();
            check(wm.Owned(aura) && wm.IsOn(aura) && Wallet.Shells == 900 && Wallet.Pearls == 18, "aura confirm delegates exact existing price and activation");
            check(!shell.IsOpen, "purchase returns to aquarium");
            shell.Open(TankMenuShell.Page.Shop); Click(shell.Shop.transform, "TabAURAS"); Click(shell.Shop.transform, "Action");
            check(!wm.IsOn(aura) && Wallet.Shells == 900, "owned aura toggles without spending");
            Click(shell.Shop.transform, "TabDECOR"); Click(shell.Shop.transform, "Action");
            Click(shell.transform, "Unlock");
            check(dm.Owned(decor) && dm.Placing && Wallet.Shells == 750 && Wallet.Pearls == 17, "decor confirm delegates purchase and placement");
            shell.Open(TankMenuShell.Page.Shop); Click(shell.Shop.transform, "TabTANK");
            check(TextNamed(shell.Shop.transform, "State") == "OWNED", "owned unplaced decor retained in Tank");
            PlayerPrefs.SetInt(testKeys[1], 1); typeof(UpgradesUI).GetMethod("Update", Instance).Invoke(shell.Shop, null);
            check(TextNamed(shell.Shop.transform, "State") == "PLACED", "placed decor state retained");
            check(TextNamed(shell.Shop.transform, "label", t => t.transform.parent.name == "Action") == "EDIT", "placed decor action is Edit");
            PlayerPrefs.DeleteKey(testKeys[0]); typeof(UpgradesUI).GetMethod("Update", Instance).Invoke(shell.Shop, null);
            check(TextNamed(shell.Shop.transform, "State") == "AVAILABLE", "affordable unlock is Available");
            PlayerPrefs.SetInt("pf_shells", 0); typeof(UpgradesUI).GetMethod("Update", Instance).Invoke(shell.Shop, null);
            check(TextNamed(shell.Shop.transform, "State") == "LOCKED", "unaffordable unlock is Locked");
            check(!shell.Shop.GetComponentInChildren<ShopItemCard>().Action.interactable, "unaffordable card disables primary action");
            typeof(UpgradesUI).GetMethod("ShowConfirm", Instance).Invoke(shell.Shop, new object[] { decor });
            check(!shell.transform.GetComponentsInChildren<Button>().First(b => b.name == "Unlock").interactable, "insufficient funds disables confirmation");
            shell.Shop.HideModals(); Click(shell.Shop.transform, "TabFISH");
            var shopScroll = shell.Shop.GetComponentInChildren<TankMenuScroll>();
            shopScroll.Content.anchoredPosition = new Vector2(0, 40);
            Click(shell.Shop.transform, "TabDECOR"); Click(shell.Shop.transform, "TabFISH");
            check(shopScroll.Content.anchoredPosition.y == 40, "category retains scroll position");
            check(ShopItemCard.ColumnsFor(438) == 2 && ShopItemCard.ColumnsFor(380) == 1, "card grid uses available width");
            bool rare;
            var unknown = new GameObject("Unknown species fixture").AddComponent<FishSpecies>(); unknown.id = "not_a_known_species";
            check(ShopItemCard.Category(unknown, out rare) == "FISH" && !rare, "unknown species do not acquire invented rarity");
            var registry = SpeciesRegistry.Get();
            if (registry != null && registry.rare.Count > 0)
                check(ShopItemCard.Category(registry.rare[0], out rare) == "RARE" && rare, "rare styling reads gift registry without exposing it in catalog");
            shell.SelectPage(TankMenuShell.Page.Tasks);
            var changed = typeof(DailyTasks).GetField("Changed", Static);
            check(ListenerCount(changed) == 1, "one task page subscriber");
            for (int i = 0; i < 8; i++)
            {
                // Edit-mode fixtures do not receive normal MonoBehaviour enable/disable messages.
                var taskPanel = shell.GetComponentInChildren<TasksPanel>(true);
                shell.SelectPage(TankMenuShell.Page.Fish); typeof(TasksPanel).GetMethod("OnDisable", Instance).Invoke(taskPanel, null);
                check(ListenerCount(changed) == 0, "hidden tasks unsubscribe");
                shell.SelectPage(TankMenuShell.Page.Tasks); typeof(TasksPanel).GetMethod("OnEnable", Instance).Invoke(taskPanel, null);
                check(ListenerCount(changed) == 1, "reopened tasks subscribe once");
            }
            shell.OpenSettings(); check(shell.Settings.IsOpen, "gear opens settings");
            shell.Settings.Close(); check(shell.CurrentPage == TankMenuShell.Page.Tasks, "settings returns to current page");
            shell.SelectPage(TankMenuShell.Page.Fish); check(shell.Roster.SelectedFish == picked, "selection survives other pages");
            shell.CloseImmediately(); typeof(TasksPanel).GetMethod("OnDisable", Instance).Invoke(shell.GetComponentInChildren<TasksPanel>(true), null);
            check(!shell.IsOpen && ListenerCount(changed) == 0, "close releases UI and subscription");
            foreach (var size in new[] { new Vector2(1920,1080), new Vector2(2340,1080), new Vector2(2400,1080), new Vector2(2048,1536) })
                foreach (bool cutout in new[] { false, true })
                {
                    var safe = new Rect(cutout ? 90 : 0, cutout ? 24 : 0, size.x - (cutout ? 144 : 0), size.y - (cutout ? 48 : 0));
                    int scale = MenuSafeArea.ScaleFor(safe); var inset = MenuSafeArea.InsetToPixels(safe, scale);
                    check(inset.width / scale >= 464 && inset.height / scale >= 250, "shell fits safe area " + size);
                }
            check(PlayerPrefs.GetString("pf_tank_v1", "") == save, "tank save unchanged");
            foreach (var path in new[] { "Assets/Resources/UI/shell.png", "Assets/Resources/UI/pearl.png",
                "Assets/Art/Gift/shell.png", "Assets/Art/Gift/pearl.png", "Assets/Art/Gift/coin_0.png",
                "Assets/Art/Gift/coin_1.png", "Assets/Art/Gift/coin_2.png", "Assets/Art/Gift/coin_3.png" })
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                check(sprite != null && importer.filterMode == FilterMode.Point && !importer.mipmapEnabled
                    && importer.alphaIsTransparency && sprite.pixelsPerUnit == 32, "currency import compatibility " + path);
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    texture.LoadImage(System.IO.File.ReadAllBytes(path));
                    var pixels = texture.GetPixels32();
                    check(pixels.Any(c => c.a == 0) && pixels.Any(c => c.a == 255), "currency has transparency and opaque readable core " + path);
                    if (path.EndsWith("pearl.png")) check(pixels.Any(c => c.a > 0 && c.a <= 80), "restrained baked pearl halo " + path);
                }
                finally { Object.DestroyImmediate(texture); }
            }
        }
        finally
        {
            EditorSceneManager.CloseScene(temp, true); SceneManager.SetActiveScene(original);
            FishController.All.Clear(); FishController.All.AddRange(fish); UnityEngine.Random.state = random;
            foreach (var k in StringKeys) { if (has[k]) PlayerPrefs.SetString(k, strings[k]); else PlayerPrefs.DeleteKey(k); }
            foreach (var k in IntKeys) { if (has[k]) PlayerPrefs.SetInt(k, ints[k]); else PlayerPrefs.DeleteKey(k); }
            foreach (var k in testKeys) PlayerPrefs.DeleteKey(k);
            PlayerPrefs.Save();
            for (int i = 0; i < fields.Count; i++) fields[i].SetValue(null, values[i]);
        }
        check(original.isDirty == dirty, "original scene unchanged");
        return "PASS: " + passed + " Tank menu checks; tank save, wallet, tasks, registries and listeners restored.";
    }

    // Evaluates rendered bounds on the current page at the real Game View resolution.
    public static string InspectRuntime()
    {
        var menu = FishCardController.Instance.Menu;
        Canvas.ForceUpdateCanvases();
        int labels = 0, buttons = 0;
        foreach (var t in menu.GetComponentsInChildren<Text>())
        {
            if (string.IsNullOrEmpty(t.text)) continue;
            if (t.horizontalOverflow == HorizontalWrapMode.Overflow && t.preferredWidth > t.rectTransform.rect.width + 1)
                throw new Exception("Text exceeds width: " + t.name + " '" + t.text + "'");
            if (t.preferredHeight > t.rectTransform.rect.height + 2)
                throw new Exception("Text exceeds height: " + t.name + " '" + t.text + "'");
            labels++;
        }
        foreach (var b in menu.GetComponentsInChildren<Button>())
        {
            if (b.name == "Backdrop" || b.GetComponentInParent<ScrollRect>() != null) continue;
            var r = ScreenRect((RectTransform)b.transform); var safe = Screen.safeArea;
            if (r.xMin < safe.xMin || r.xMax > safe.xMax || r.yMin < safe.yMin || r.yMax > safe.yMax)
                throw new Exception("Control outside safe area: " + b.name);
            buttons++;
        }
        return Screen.width + "x" + Screen.height + " " + menu.CurrentPage + ": " + labels + " labels, " + buttons + " controls fit.";
    }
    static Rect ScreenRect(RectTransform rt)
    {
        var corners = new Vector3[4]; rt.GetWorldCorners(corners);
        return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
    }
    static int ListenerCount(FieldInfo field) => (field.GetValue(null) as Delegate)?.GetInvocationList().Length ?? 0;
    static void SetSingleton(Type type, object value) => type.GetField("<Instance>k__BackingField", Static).SetValue(null, value);
    static void Click(Transform root, string name) => root.GetComponentsInChildren<Button>().First(b => b.name == name).onClick.Invoke();
    static string TextNamed(Transform root, string name, Func<Text, bool> extra = null)
        => root.GetComponentsInChildren<Text>().First(t => t.name == name && (extra == null || extra(t))).text;
}
