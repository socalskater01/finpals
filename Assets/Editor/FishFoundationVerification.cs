using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Repeatable integration checks in an unsaved temporary scene. Never writes PlayerPrefs.
public static class FishFoundationVerification
{
    const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;
    const BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;

    [MenuItem("Tools/Tiny Tides/Verify Fish Foundation")]
    public static void RunFromMenu() { Debug.Log(Run()); }

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("Run only in Edit mode after compilation.");
        var originalScene = SceneManager.GetActiveScene();
        bool originalDirty = originalScene.isDirty;
        string originalSave = PlayerPrefs.GetString("pf_tank_v1", "");
        var originalFish = FishController.All.ToArray();
        var originalFood = FoodPellet.All.ToArray();
        var eventField = typeof(FishGameplayEvents).GetField("Occurred", PrivateStatic);
        var originalListeners = eventField.GetValue(null);
        var ownersField = typeof(FishIdentity).GetField("owners", PrivateStatic);
        var owners = (Dictionary<string, FishIdentity>)ownersField.GetValue(null);
        var originalOwners = new Dictionary<string, FishIdentity>(owners);
        var envField = typeof(TankEnvironment).GetField("<Instance>k__BackingField", PrivateStatic);
        var originalEnv = envField.GetValue(null);
        // A previous Play session can leave destroyed Unity objects in singleton fields.
        // Isolate reward/audio/UI callbacks so these checks can never spend or award anything.
        var isolatedFields = new[]
        {
            typeof(CurrencyManager).GetField("<Instance>k__BackingField", PrivateStatic),
            typeof(AudioManager).GetField("<Instance>k__BackingField", PrivateStatic),
            typeof(FishCardController).GetField("<Instance>k__BackingField", PrivateStatic)
        };
        var isolatedValues = new object[isolatedFields.Length];
        var temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(temp);
        int passed = 0, existingFishChecked = 0;
        Action<bool, string> check = (ok, description) =>
        {
            if (!ok) throw new Exception("Fish foundation verification failed: " + description);
            passed++;
        };
        var events = new List<FishGameplayEvent>();
        Action<FishGameplayEvent> observer = e => events.Add(e);
        try
        {
            for (int i = 0; i < isolatedFields.Length; i++)
            {
                isolatedValues[i] = isolatedFields[i].GetValue(null);
                isolatedFields[i].SetValue(null, null);
            }
            FishController.All.Clear(); FoodPellet.All.Clear();
            Reset(typeof(FishIdentity)); Reset(typeof(FishGameplayEvents));
            FishGameplayEvents.Occurred += observer;
            var camera = new GameObject("Verification Camera").AddComponent<Camera>();
            camera.tag = "MainCamera"; camera.orthographic = true; camera.orthographicSize = 5;

            const string legacyJson = "{\"fish\":[{\"species\":\"goldfish\",\"name\":\"legacy\",\"hunger\":6,\"energy\":5,\"stress\":2,\"curiosity\":6,\"bold\":4,\"social\":7,\"trust\":8,\"stage\":2,\"growth\":0.4,\"scale\":1,\"sat\":1,\"bri\":1,\"sawEat\":true}]}";
            var legacy = JsonUtility.FromJson<TankSaveData>(legacyJson);
            check(legacy.schemaVersion == 0 && legacy.fish[0].fishId == null, "legacy JSON reads without identity");
            var fish = Prepare(TankSave.Spawn(legacy.fish[0]));
            var identity = fish.GetComponent<FishIdentity>();
            string id = identity.Id;
            check(Guid.TryParse(id, out _) && identity.IsPersistent, "legacy fish receives Guid");
            check(identity.CreationSource == FishCreationSource.LoadedFish && identity.CreatedAtUnixMs > 0, "legacy provenance and migration time");
            check(fish.State.hunger == 6 && fish.State.energy == 5 && fish.State.trust == 8 && fish.State.sawEat, "legacy gameplay fields survive");
            check(events.Count == 0, "restoring is not a gameplay experience");

            var saved = TankSave.Capture(fish);
            long created = saved.createdAtUnixMs;
            var envelope = new TankSaveData { schemaVersion = TankSave.CurrentSchemaVersion };
            envelope.fish.Add(saved);
            var roundTrip = JsonUtility.FromJson<TankSaveData>(JsonUtility.ToJson(envelope));
            check(roundTrip.schemaVersion == TankSave.CurrentSchemaVersion && roundTrip.fish[0].fishId == id, "versioned JSON preserves ID");
            DestroyFish(fish);
            fish = Prepare(TankSave.Spawn(roundTrip.fish[0]));
            identity = fish.GetComponent<FishIdentity>();
            check(identity.Id == id && identity.CreatedAtUnixMs == created, "restore preserves identity and timestamp");

            var duplicate = Prepare(TankSave.Spawn(saved));
            check(duplicate.GetComponent<FishIdentity>().Id != id, "duplicate saved IDs repaired for concurrent fish");
            DestroyFish(duplicate);

            foreach (var source in new[] { FishCreationSource.StartingFish, FishCreationSource.PurchasedFish,
                FishCreationSource.GiftFish, FishCreationSource.DebugOther })
            {
                var other = new GameObject("Identity check").AddComponent<FishIdentity>();
                other.InitializeNew(source);
                check(other.Id != id && other.CreationSource == source, "new " + source + " identity");
                string otherId = other.Id;
                var record = new FishSave { fishId = otherId, createdAtUnixMs = other.CreatedAtUnixMs, creationSource = source };
                Object.DestroyImmediate(other.gameObject);
                var restored = new GameObject("Restore check").AddComponent<FishIdentity>();
                restored.Restore(record);
                check(restored.Id == otherId && restored.CreationSource == source, "origin survives load: " + source);
                Object.DestroyImmediate(restored.gameObject);
            }

            var preview = Prepare(TankSave.Spawn(saved, preview: true));
            Call(preview.State, "Start");
            check(preview.GetComponent<FishIdentity>().IsPreview && string.IsNullOrEmpty(preview.GetComponent<FishIdentity>().Id), "preview has no persistent identity even after Start");
            check(TankSave.Capture(preview) == null, "preview excluded from capture");
            int before = events.Count;
            preview.State.Ate(); preview.State.Startled();
            check(events.Count == before, "preview emits no persistent fish experiences");
            DestroyFish(preview);

            // Exercise the real UI commit method; no canvas input is required.
            var card = new GameObject("Rename verification").AddComponent<FishDetailsUI>();
            var input = new GameObject("Input", typeof(RectTransform)).AddComponent<TMPro.TMP_InputField>();
            var label = new GameObject("Name", typeof(RectTransform)).AddComponent<TMPro.TextMeshProUGUI>();
            Set(card, "<Target>k__BackingField", fish.State); Set(card, "nameInput", input); Set(card, "nameText", label);
            Set(card, "editingName", true);
            Call(card, "EndRename", "renamed");
            check(fish.State.fishName == "renamed" && identity.Id == id, "UI rename preserves identity");
            check(events.Count == before + 1 && events[before].Type == FishGameplayEventType.FishRenamed && events[before].SubjectFishId == id, "confirmed rename event");
            Set(card, "editingName", true); Call(card, "EndRename", "renamed");
            Set(card, "editingName", true); Call(card, "EndRename", "   ");
            check(events.Count == before + 1, "unchanged/empty rename emits nothing");
            check(TankSave.Capture(fish).fishId == id, "capture after rename preserves ID");

            // The successful bite path calls FoodPellet.Eat before FishState.Ate.
            fish.transform.position = Vector3.zero;
            var food = new GameObject("Food", typeof(SpriteRenderer)).AddComponent<FoodPellet>();
            food.transform.position = new Vector3(fish.mouthOffset, 0, 0);
            fish.GetComponent<SpriteRenderer>().flipX = false;
            before = events.Count;
            var manager = new GameObject("TankManager verification").AddComponent<TankManager>();
            manager.foodPrefab = food.gameObject;
            Call(manager, "DropFood", Vector2.zero);
            check(events.Count == before + 1 && fish.State.hunger == 6, "food drop observation does not feed or mutate fish");
            // Eat destroys the food at end of frame; invoke the confirmed state endpoint here
            // rather than calling runtime Destroy in Edit mode. The bite call order is inspected separately.
            fish.State.Ate();
            check(fish.State.hunger == 0 && Mathf.Approximately(fish.State.trust, 8.6f), "feeding effects unchanged");
            check(events[events.Count - 1].Type == FishGameplayEventType.FishFed && events[events.Count - 1].SubjectFishId == id, "fed event has subject");

            float trustBefore = fish.State.trust;
            before = events.Count;
            fish.Scatter(Vector2.left);
            check(fish.IsScattering && fish.State.lastAction == "flee" && Mathf.Approximately(fish.State.trust, trustBefore - 0.5f), "scatter action unchanged");
            check(events.Count == before + 1 && events[before].Type == FishGameplayEventType.FishStartled, "scatter emits once");
            before = events.Count;
            for (int i = 0; i < 60; i++) fish.State.CalmTouch(1f / 60f);
            check(events.Count == before, "continuous soothing does not spam state events");
            Call(manager, "ObserveSoothe", fish.State, 0f);
            check(events.Count == before, "zero-duration soothing does not emit");
            for (int i = 0; i < 60; i++)
            {
                fish.State.CalmTouch(1f / 60f);
                Call(manager, "ObserveSoothe", fish.State, 1f / 60f);
            }
            check(events.Count == before + 1 && events[before].Type == FishGameplayEventType.FishSoothed, "sixty hold frames produce one soothing event");
            ((HashSet<FishState>)typeof(TankManager).GetField("soothedThisHold", PrivateInstance).GetValue(manager)).Clear();
            fish.State.CalmTouch(0.1f); Call(manager, "ObserveSoothe", fish.State, 0.1f);
            check(events.Count == before + 2, "next hold can produce one new experience");

            var env = new GameObject("Environment").AddComponent<TankEnvironment>();
            Call(env, "Awake"); env.MarkPlayerActive(); env.LightOn = true;
            env.reef = new GameObject("Reef").transform;
            fish.State.stage = 1; fish.State.growth = 1;
            before = events.Count; Call(fish.State, "Update");
            check(fish.State.stage == 2 && fish.State.growth == 0, "stage transition unchanged");
            check(events.Count == before + 1 && events[before].Type == FishGameplayEventType.FishStageChanged && events[before].Value == 2, "stage event once");

            var dad = Prepare(TankSave.Spawn(legacy.fish[0]));
            string dadId = dad.GetComponent<FishIdentity>().Id;
            var breeder = new GameObject("Breeder").AddComponent<BreedingManager>();
            before = events.Count;
            Call(breeder, "SpawnFry", fish, dad, Vector2.zero);
            // In Edit mode a clone's Awake isn't guaranteed; find it by the existing birth name.
            FishController baby = null;
            foreach (var root in temp.GetRootGameObjects())
                if (root.name == "Fish (fry)") baby = root.GetComponent<FishController>();
            baby = Prepare(baby);
            var babyId = baby.GetComponent<FishIdentity>();
            check(babyId.Id != id && babyId.Id != dadId && babyId.CreationSource == FishCreationSource.Newborn, "real SpawnFry gives fresh identity");
            check(babyId.MotherId == id && babyId.FatherId == dadId && baby.State.stage == 0, "newborn parents and stage");
            check(events.Count == before + 2 && events[before].Type == FishGameplayEventType.FishBorn && events[before].SubjectFishId == babyId.Id && events[before + 1].Type == FishGameplayEventType.FishBreedingCompleted, "birth and breeding events after initialization");
            var babySave = TankSave.Capture(baby);
            DestroyFish(baby);
            baby = Prepare(TankSave.Spawn(babySave));
            check(baby.GetComponent<FishIdentity>().MotherId == id && baby.GetComponent<FishIdentity>().FatherId == dadId, "parent IDs survive round trip");

            FoodPellet.All.Add(food);
            var observation = FishObservation.Capture(fish);
            check(observation.FishId == id && observation.DisplayName == "renamed" && observation.Species == "goldfish", "typed identity observation");
            check(observation.Hunger == fish.State.hunger && observation.Trust == fish.State.trust, "typed internal observation");
            check(observation.HasNearestFood && observation.NearestFoodDistance.HasValue && observation.HasNearestFish && observation.NearestFishId != null, "typed nearby entities");
            check(observation.ReefDistance.HasValue && !observation.BubbleDistance.HasValue && observation.DayPhase == FishDayPhase.Day, "missing landmarks explicit");
            before = events.Count;
            var snapshot = FishWorldSnapshot.Capture();
            check(snapshot.Fish.Count == FishController.All.Count && events.Count == before, "snapshot has no side effects");

            var existing = TankSave.Load();
            if (existing != null && existing.fish != null)
            {
                foreach (var entry in existing.fish)
                {
                    if (entry == null) continue;
                    var restored = Prepare(TankSave.Spawn(entry));
                    check(restored != null && restored.GetComponent<FishIdentity>().IsPersistent, "existing player's fish loads");
                    check(restored.State.fishName == entry.name && restored.State.hunger == entry.hunger && restored.State.stage == entry.stage, "existing player's state preserved");
                    existingFishChecked++;
                    DestroyFish(restored);
                }
            }
            var ids = new HashSet<string>();
            foreach (var f in FishController.All)
                if (f != null) check(ids.Add(f.GetComponent<FishIdentity>().Id), "all concurrent identities unique");

            // Simulate the same SubsystemRegistration reset used with domain reload disabled.
            for (int session = 0; session < 2; session++)
            {
                Reset(typeof(FishGameplayEvents));
                int received = 0;
                Action<FishGameplayEvent> once = e => received++;
                FishGameplayEvents.Occurred += once;
                FishGameplayEvents.Publish(new FishGameplayEvent(FishGameplayEventType.PlayerDroppedFood));
                check(received == 1, "single subscription after session reset");
                Reset(typeof(FishGameplayEvents));
                FishGameplayEvents.Publish(new FishGameplayEvent(FishGameplayEventType.PlayerDroppedFood));
                check(received == 1, "old subscription cleared");
            }
            Reset(typeof(FishIdentity));
            check(owners.Count == 0, "identity registry reset");
            FishIdentity.EnsurePersistent(fish);
            check(identity.Id == id && owners.Count == 1, "registry can reclaim surviving identity");
        }
        finally
        {
            SceneManager.SetActiveScene(originalScene);
            EditorSceneManager.CloseScene(temp, true);
            FishController.All.Clear(); FishController.All.AddRange(originalFish);
            FoodPellet.All.Clear(); FoodPellet.All.AddRange(originalFood);
            eventField.SetValue(null, originalListeners);
            owners.Clear(); foreach (var pair in originalOwners) owners.Add(pair.Key, pair.Value);
            envField.SetValue(null, originalEnv);
            for (int i = 0; i < isolatedFields.Length; i++) isolatedFields[i].SetValue(null, isolatedValues[i]);
        }
        check(PlayerPrefs.GetString("pf_tank_v1", "") == originalSave, "player save remains byte-for-byte unchanged");
        check(originalScene.isDirty == originalDirty, "original scene dirty state unchanged");
        return "PASS: " + passed + " checks; " + existingFishChecked + " existing saved fish loaded. No player save writes; original scene restored.";
    }

    static FishController Prepare(FishController fish)
    {
        if (fish == null) throw new Exception("Fish failed to spawn.");
        if (fish.State == null) Call(fish, "Awake");
        if (!FishController.All.Contains(fish)) FishController.All.Add(fish);
        return fish;
    }

    static void DestroyFish(FishController fish)
    {
        FishController.All.Remove(fish); // Edit-mode lifecycle differs from Play mode.
        Object.DestroyImmediate(fish.gameObject);
    }

    static void Reset(Type type) { type.GetMethod("ResetStatics", PrivateStatic).Invoke(null, null); }
    static void Set(object target, string field, object value) { target.GetType().GetField(field, PrivateInstance).SetValue(target, value); }
    static object Call(object target, string method, params object[] args)
    {
        return target.GetType().GetMethod(method, PrivateInstance).Invoke(target, args);
    }
}
