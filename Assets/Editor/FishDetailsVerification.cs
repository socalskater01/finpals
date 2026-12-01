using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Read-only save fixtures in an unsaved scene. No fish controllers, identity creation,
// simulated ticks or TankSave.Save calls; rename is exercised separately by Foundation.
public static class FishDetailsVerification
{
    [MenuItem("Tools/Tiny Tides/Verify Fish Details")]
    public static void Menu() { Debug.Log(Run()); }

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("Run in Edit mode after compilation.");
        var original = SceneManager.GetActiveScene(); bool dirty = original.isDirty;
        string save = PlayerPrefs.GetString("pf_tank_v1", "");
        int shells = Wallet.Shells, pearls = Wallet.Pearls;
        float timeScale = Time.timeScale;
        var audioField = typeof(AudioManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
        var audio = audioField.GetValue(null);
        var temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(temp);
        int passed = 0, savedCount = 0;
        Action<bool, string> check = (ok, label) => { if (!ok) throw new Exception("Fish Details: " + label); passed++; };
        try
        {
            audioField.SetValue(null, null);
            new GameObject("Camera").AddComponent<Camera>();
            new GameObject("Light").AddComponent<Light>().type = LightType.Directional;
            var canvas = PixelUI.CreateCanvas("Details verification", 100);
            var ui = PixelUI.Rect("Details", canvas.transform, 0, 0, 444, 278).gameObject.AddComponent<FishDetailsUI>();
            var fish = new GameObject("Read-only state fixture").AddComponent<FishState>();
            var species = fish.gameObject.AddComponent<FishSpecies>();
            var records = TankSave.Load()?.fish;
            if (records != null) foreach (var record in records)
            {
                fish.Restore(record);
                var source = SpeciesRegistry.Get().Find(record.species);
                species.displayName = source != null ? source.displayName : "Goldfish";
                species.cardIcon = source != null ? source.cardIcon : null;
                string stateBefore = JsonUtility.ToJson(fish);
                ui.Open(fish);
                check(ui.Target == fish && ui.IsOpen, "saved fish opens: " + record.name);
                check(Label(ui, "FishName") == FishDetailsUI.DisplayName(record.name), "name: " + record.name);
                check(Label(ui, "FishIdentity") == species.displayName + " • " + fish.StageName, "species and stage");
                float[] values = { record.hunger, record.energy, record.stress, record.curiosity, record.bold, record.social, record.trust };
                for (int i = 0; i < values.Length; i++)
                    check(ui.DisplayedValue((FishDetailStat)i) == FishDetailsPresentation.Number(values[i]), "authoritative stat " + i);
                foreach (FishDetailStat stat in Enum.GetValues(typeof(FishDetailStat)))
                {
                    ui.GetComponentsInChildren<Button>().Single(b => b.name == "Stat" + stat).onClick.Invoke();
                    check(ui.HasInfoOpen && ui.SelectedStat == stat, "tap " + stat);
                    check(ui.GetComponentsInChildren<TMPro.TMP_Text>().Single(t => t.name == "Explanation").text
                        == FishDetailsPresentation.Explanation(stat), "explanation " + stat);
                    check(ui.GetComponentsInChildren<Button>().Count(b => b.name == "StatExplanation") == 1, "one contextual card");
                    ui.GetComponentsInChildren<Button>().Single(b => b.name == "StatExplanation").onClick.Invoke();
                    check(ui.HasInfoOpen, "tap inside stays open");
                    ui.GetComponentsInChildren<Button>().Single(b => b.name == "StatInfoLayer").onClick.Invoke();
                    check(!ui.HasInfoOpen, "tap outside closes");
                }
                check(JsonUtility.ToJson(fish) == stateBefore, "viewing changes no state or discovery flags");
                ui.Close(); savedCount++;
            }
            fish.fishName = "Test fish"; fish.bold = 2; fish.social = 8; fish.curiosity = 9;
            check(FishDetailsPresentation.Personality(fish) == "SHY • SOCIAL • CURIOUS", "traits mapped independently");
            string summary = FishDetailsPresentation.Personality(fish);
            fish.hunger = 10; fish.energy = 0; fish.stress = 10;
            check(FishDetailsPresentation.Personality(fish) == summary, "needs cannot become personality labels");
            check(FishDetailsPresentation.Current(fish) == FishCurrentState.Stressed, "visible stress priority");
            fish.stress = 0;
            check(FishDetailsPresentation.Current(fish) == FishCurrentState.Hungry, "hunger priority");
            fish.hunger = 0;
            check(FishDetailsPresentation.Current(fish) == FishCurrentState.Tired, "low energy");
            fish.energy = 10;
            check(FishDetailsPresentation.Current(fish) == FishCurrentState.Calm, "calm default");
            foreach (int score in new[] { 0, 2, 3, 4, 5, 6, 7, 8, 9, 10 })
            {
                fish.bold = fish.social = fish.curiosity = score;
                string expected = score <= 3 ? "SHY • INDEPENDENT • CAUTIOUS" : score >= 7 ? "BOLD • SOCIAL • CURIOUS" : "BALANCED TRAITS";
                check(FishDetailsPresentation.Personality(fish) == expected, "trait boundary " + score);
                string bond = score <= 2 ? "Still getting used to you." : score <= 4 ? "Starting to recognize you."
                    : score <= 6 ? "Feels comfortable around you." : score <= 8 ? "Trusts you." : "Trusts you deeply.";
                check(FishDetailsPresentation.Bond(score) == bond, "bond boundary " + score);
            }
            ui.Open(fish);
            check(ui.GetComponentsInChildren<Text>(true).Length == 0, "Details has no competing legacy text renderer");
            var sdfLabels = ui.GetComponentsInChildren<TMPro.TMP_Text>(true);
            check(sdfLabels.All(t => t.transform.localScale == Vector3.one), "Details text transforms stay at unit scale");
            check(sdfLabels.All(t => t.font.atlasWidth >= 2048 && t.font.atlasPadding >= 10
                && t.font.atlasTexture.filterMode == FilterMode.Bilinear), "Details mobile SDF quality");
            check(sdfLabels.All(t => t.font.boldSpacing == 0), "bold labels do not gain excess tracking");
            int objects = ui.GetComponentsInChildren<Transform>(true).Length;
            fish.hunger = 4.2f; fish.energy = 6.3f; fish.stress = 1.4f; fish.curiosity = 8.5f;
            fish.bold = 2.6f; fish.social = 7.7f; fish.trust = 9.8f;
            ui.OpenStat(FishDetailStat.Hunger); ui.RefreshNow(true);
            string[] expectedValues = { "4.2/10", "6.3/10", "1.4/10", "8.5/10", "2.6/10", "7.7/10", "9.8/10" };
            for (int i = 0; i < 7; i++) check(ui.DisplayedValue((FishDetailStat)i) == expectedValues[i], "live refresh " + i);
            check(ui.GetComponentsInChildren<TMPro.TMP_Text>().Single(t => t.name == "Value" && t.transform.parent.name == "StatExplanation").text == "4.2/10", "open info refreshes");
            check(ui.GetComponentsInChildren<Transform>(true).Length == objects, "refresh reuses UI objects");
            check(ui.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("Stat") && b.name != "StatExplanation" && b.name != "StatInfoLayer")
                .All(b => ((RectTransform)b.transform).rect.height >= 26), "stat hit areas larger than bars");
            check(ui.GetComponentsInChildren<Transform>(true).Single(t => t.name == "FutureRelationships").gameObject.activeSelf == false,
                "relationships remain hidden until presentation is ready");
            ui.OpenMemories();
            check(ui.HasMemoriesOpen && !ui.HasInfoOpen && ui.MemoryCount == 0, "missing memory store has no fabricated memories");
            ui.CloseMemories();
            ui.BeginRename(); check(ui.IsEditingName, "pencil opens name entry");
            ui.Close(); check(!ui.IsEditingName && !ui.HasInfoOpen, "closing cancels transient input");
            check(Time.timeScale == timeScale, "view does not pause simulation");
            check(Wallet.Shells == shells && Wallet.Pearls == pearls, "view cannot change currency");
            check(PlayerPrefs.GetString("pf_tank_v1", "") == save, "save byte-for-byte unchanged");
        }
        finally
        {
            EditorSceneManager.CloseScene(temp, true); SceneManager.SetActiveScene(original);
            audioField.SetValue(null, audio);
        }
        check(original.isDirty == dirty, "original scene untouched");
        return "PASS: " + passed + " Fish Details checks, including all " + savedCount + " saved fish; save unchanged.";
    }
    static string Label(Component root, string name) => root.GetComponentsInChildren<TMPro.TMP_Text>().Single(t => t.name == name).text;
}
