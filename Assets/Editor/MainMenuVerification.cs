using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Menu checks never enter the real Tank, clear its save, or create persistent fish.
public static class MainMenuVerification
{
    [MenuItem("Tools/Tiny Tides/Verify Main Menu")]
    public static void Menu() { Debug.Log(Run()); }

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("Run in Edit mode after compilation.");
        var original = SceneManager.GetActiveScene();
        bool dirty = original.isDirty;
        string saved = PlayerPrefs.GetString("pf_tank_v1", "");
        bool tutorialSeenKey = PlayerPrefs.HasKey(TutorialUI.SEEN_KEY);
        int tutorialSeen = PlayerPrefs.GetInt(TutorialUI.SEEN_KEY);
        var audioField = typeof(AudioManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
        var originalAudio = audioField.GetValue(null);
        var keepOut = FishController.KeepOut;
        var temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(temp);
        int passed = 0;
        Action<bool, string> check = (ok, label) => { if (!ok) throw new Exception("Main menu: " + label); passed++; };
        try
        {
            audioField.SetValue(null, null);
            check(HatcheryManager.CountSavedFish(null) == 0, "missing save");
            check(HatcheryManager.CountSavedFish(new TankSaveData { fish = null }) == 0, "missing fish list");
            var sparse = new TankSaveData(); sparse.fish.Add(null); sparse.fish.Add(new FishSave());
            check(HatcheryManager.CountSavedFish(sparse) == 1, "null entries excluded");
            int cont = 0, start = 0, confirm = 0, pair = 0, back = 0;
            var view = MainMenuView.Create(new MainMenuView.Actions
            {
                Continue = () => cont++, StartAquarium = () => start++, ConfirmNewTank = () => confirm++,
                StartPair = () => pair++, BackFromPick = () => back++
            });
            var root = view.transform;
            view.ShowLanding(true, 13);
            check(TextAt(root, "SafeArea/Content/Landing/Primary/label") == "CONTINUE", "returning primary");
            check(root.Find("SafeArea/ResidentCount") == null, "Residents removed completely");
            check(root.Find("SafeArea/Content/Brand/SubtitleUnderline") != null, "subtitle underline");
            check(MainMenuView.FormatTip("Example").Contains("Tips:"), "explicit Tips prefix");
            check(!root.GetComponentsInChildren<Transform>(true).Any(t => t.name == "TipContainer" || t.name == "FishCount"), "no tip/count cards");
            Click(root, "SafeArea/Content/Landing/Primary");
            check(cont == 1 && start == 0, "Continue dispatch");
            Click(root, "SafeArea/Content/Landing/Secondary/NewTank");
            check(view.IsModalOpen && confirm == 0, "New Tank only opens confirmation");
            Click(root, "SafeArea/NewTankConfirmation/Panel/Cancel");
            check(!view.IsModalOpen && confirm == 0, "cancel preserves tank");
            Click(root, "SafeArea/Content/Landing/Secondary/NewTank");
            Click(root, "SafeArea/NewTankConfirmation/Panel/Confirm");
            check(confirm == 1 && !view.IsModalOpen, "explicit confirmation dispatch once");
            Click(root, "SafeArea/Content/Landing/Secondary/Collection");
            check(view.IsModalOpen, "Collection opens");
            Click(root, "SafeArea/Collection/Panel/Back");
            check(!view.IsModalOpen, "Collection closes");
            Click(root, "SafeArea/Content/Landing/Tutorial");
            check(view.IsModalOpen, "Tutorial opens");
            root.GetComponentInChildren<TutorialUI>(true).Close();
            Click(root, "SafeArea/Content/Landing/Settings");
            check(view.IsModalOpen && !root.Find("SafeArea/SettingsHost/Settings/Panel/Title").gameObject.activeSelf,
                "Settings hides Tank-only save action");
            Click(root, "SafeArea/SettingsHost/Settings/Panel/Back");
            check(!view.IsModalOpen, "Settings closes");
            view.ShowLanding(false, 0);
            check(TextAt(root, "SafeArea/Content/Landing/Primary/label") == "START AQUARIUM", "new player primary");
            check(!root.Find("SafeArea/Content/Landing/Secondary").gameObject.activeSelf &&
                root.Find("SafeArea/ResidentCount") == null, "new player has no fake save controls");
            Click(root, "SafeArea/Content/Landing/Primary");
            check(start == 1 && cont == 1, "Start Aquarium dispatch");
            view.ShowPicker();
            Click(root, "SafeArea/Picker/StartPair"); Click(root, "SafeArea/Picker/Back");
            check(pair == 1 && back == 1, "existing picker dispatch");
            check(root.GetComponentsInChildren<TasksChip>(true).Length == 0 && root.GetComponentsInChildren<TasksPanel>(true).Length == 0,
                "no gameplay task HUD");
            check(root.GetComponent<PixelCanvasScaler>().enabled == false, "menu scaler does not race shared scaler");
            var sizes = new[] { new Vector2(1920,1080), new Vector2(2340,1080), new Vector2(2400,1080),
                new Vector2(2048,1536), new Vector2(1280,720), new Vector2(960,540) };
            foreach (var size in sizes)
                foreach (bool cutout in new[] { false, true })
                {
                    var safe = new Rect(cutout ? 90 : 0, cutout ? 20 : 0, size.x - (cutout ? 132 : 0), size.y - (cutout ? 36 : 0));
                    int scale = MenuSafeArea.ScaleFor(safe);
                    var inset = MenuSafeArea.InsetToPixels(safe, scale);
                    check(inset.xMin >= safe.xMin && inset.yMin >= safe.yMin && inset.xMax <= safe.xMax && inset.yMax <= safe.yMax,
                        "cutout-safe rounding " + size);
                    check(inset.width / scale >= 340 && inset.height / scale >= 262, "content and footer fit " + size);
                }
            var logo = root.GetComponentInChildren<LogoUI>();
            check(logo.Width == 216 && logo.Height == 50, "illustrated wordmark has responsive proportions");
            foreach (var image in logo.GetComponentsInChildren<Image>())
                check(image.sprite != null && image.sprite.texture.filterMode == FilterMode.Point, "crisp logo " + image.name);
            check(PlayerPrefs.GetString("pf_tank_v1", "") == saved, "all menu operations leave tank save unchanged");
            view.ReleaseFishQuietZone();
            check(FishController.KeepOut == keepOut, "no quiet zone installed outside Hatchery");
        }
        finally
        {
            EditorSceneManager.CloseScene(temp, true);
            SceneManager.SetActiveScene(original);
            audioField.SetValue(null, originalAudio);
            FishController.KeepOut = keepOut;
            if (tutorialSeenKey) PlayerPrefs.SetInt(TutorialUI.SEEN_KEY, tutorialSeen); else PlayerPrefs.DeleteKey(TutorialUI.SEEN_KEY);
            PlayerPrefs.Save();
        }
        check(original.isDirty == dirty, "original scene dirtiness unchanged");
        return "PASS: " + passed + " menu checks; tank save unchanged, tutorial preference restored.";
    }

    // Call at each actual Game View size; evaluates the live hierarchy, not a duplicate layout.
    public static string InspectRuntime()
    {
        if (!EditorApplication.isPlaying) throw new InvalidOperationException("Inspect the running Hatchery.");
        var view = Object.FindFirstObjectByType<MainMenuView>();
        if (view == null) throw new Exception("No main menu view.");
        var buttons = view.GetComponentsInChildren<Button>().Where(b => b.gameObject.activeInHierarchy).ToArray();
        var rectangles = buttons.Select(b => ScreenRect((RectTransform)b.transform)).ToArray();
        var safe = Screen.safeArea;
        for (int i = 0; i < rectangles.Length; i++)
        {
            var r = rectangles[i];
            if (r.xMin < safe.xMin || r.xMax > safe.xMax || r.yMin < safe.yMin || r.yMax > safe.yMax)
                throw new Exception("Control outside safe area: " + buttons[i].name);
            for (int j = i + 1; j < rectangles.Length; j++)
                if (r.Overlaps(rectangles[j])) throw new Exception("Overlapping controls: " + buttons[i].name + "/" + buttons[j].name);
        }
        foreach (var text in view.GetComponentsInChildren<Text>())
        {
            if (string.IsNullOrEmpty(text.text)) continue;
            if (text.horizontalOverflow == HorizontalWrapMode.Overflow && text.preferredWidth > text.rectTransform.rect.width + 1)
                throw new Exception("Text wider than its bounds: " + text.name);
            if (text.preferredHeight > text.rectTransform.rect.height + 2)
                throw new Exception("Text taller than its bounds: " + text.name);
        }
        if (view.GetComponentsInChildren<TasksChip>(true).Length != 0) throw new Exception("Gameplay HUD still present.");
        foreach (var identity in Object.FindObjectsByType<FishIdentity>(FindObjectsSortMode.None))
            if (!identity.IsPreview || identity.IsPersistent || !string.IsNullOrEmpty(identity.Id))
                throw new Exception("Persistent identity in Hatchery: " + identity.name);
        return "PASS: " + Screen.width + "x" + Screen.height + ", " + buttons.Length +
            " visible controls inside safe area, no overlap or text overflow, previews have no persistent IDs.";
    }

    static Rect ScreenRect(RectTransform rect)
    {
        var corners = new Vector3[4]; rect.GetWorldCorners(corners);
        return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
    }
    static string TextAt(Transform root, string path) => root.Find(path).GetComponent<Text>().text;
    static void Click(Transform root, string path) => root.Find(path).GetComponent<Button>().onClick.Invoke();
}
