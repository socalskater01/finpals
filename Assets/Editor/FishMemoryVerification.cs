using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Repeatable, isolated checks. Does not write PlayerPrefs or save scene assets.
public static class FishMemoryVerification
{
    const BindingFlags Static = BindingFlags.NonPublic | BindingFlags.Static;
    const BindingFlags Instance = BindingFlags.NonPublic | BindingFlags.Instance;
    [MenuItem("Tools/Tiny Tides/Verify Fish Memory")]
    public static void RunFromMenu() { Debug.Log(Run()); }

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("Run in Edit mode after compilation.");
        var original = SceneManager.GetActiveScene();
        bool dirty = original.isDirty;
        string save = PlayerPrefs.GetString("pf_tank_v1", "");
        var all = FishController.All.ToArray();
        var food = FoodPellet.All.ToArray();
        var bus = typeof(FishGameplayEvents).GetField("Occurred", Static);
        var listeners = bus.GetValue(null);
        var owners = (Dictionary<string, FishIdentity>)typeof(FishIdentity).GetField("owners", Static).GetValue(null);
        var previousOwners = new Dictionary<string, FishIdentity>(owners);
        var temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(temp);
        int passed = 0;
        Action<bool, string> check = (ok, name) => { if (!ok) throw new Exception("Memory verification: " + name); passed++; };
        try
        {
            FishController.All.Clear(); FoodPellet.All.Clear(); owners.Clear(); bus.SetValue(null, null);
            var fish = Spawn(); var identity = fish.GetComponent<FishIdentity>(); string id = identity.Id;
            var data = fish.GetComponent<FishMemoryComponent>();
            float trust = fish.State.trust, hunger = fish.State.hunger;
            check(data.Memories.Count == 0 && data.Relationships.Count == 0, "new fish starts empty");
            var fed = Event(FishGameplayEventType.FishFed, id, 1000);
            FishGameplayEvents.Publish(fed);
            check(data.Memories.Count == 1 && data.Memories.GetRecentMemories(1)[0].type == FishMemoryType.FedByPlayer, "one fed event creates one memory");
            check(data.Memories.GetRecentMemories(1)[0].valence == FishMemoryValence.Positive && data.Memories.GetRecentMemories(1)[0].importance == 4, "fed classification");
            FishGameplayEvents.Publish(fed);
            check(data.Memories.Count == 1, "exact replay suppressed");
            FishGameplayEvents.Publish(Event(FishGameplayEventType.FishFed, id, 1000));
            check(data.Memories.Count == 2, "separate real meals at same timestamp retained");
            FishGameplayEvents.Publish(Event(FishGameplayEventType.PlayerDroppedFood, id, 2000));
            check(data.Memories.Count == 2, "dropped food is not personal feeding");
            FishGameplayEvents.Publish(Event(FishGameplayEventType.FishStartled, id, 3000));
            var startled = data.Memories.GetMemoriesOfType(FishMemoryType.StartledByPlayer, 1)[0];
            check(startled.valence == FishMemoryValence.Negative && startled.importance == 6, "startled classification");
            FishGameplayEvents.Publish(Event(FishGameplayEventType.FishSoothed, id, 4000));
            var soothed = data.Memories.GetMemoriesOfType(FishMemoryType.SoothedByPlayer, 1)[0];
            check(soothed.valence == FishMemoryValence.Positive && soothed.importance == 4, "soothed classification");
            for (int i = 0; i < 60; i++) FishGameplayEvents.Publish(Event(FishGameplayEventType.FishSoothed, id, 4000 + i));
            check(data.Memories.GetMemoriesOfType(FishMemoryType.SoothedByPlayer, 100).Count == 1, "short duplicate chain suppressed");
            FishGameplayEvents.Publish(Event(FishGameplayEventType.FishSoothed, id, 5000));
            check(data.Memories.GetMemoriesOfType(FishMemoryType.SoothedByPlayer, 100).Count == 2, "later experience retained");
            FishGameplayEvents.Publish(Event(FishGameplayEventType.FishBorn, id, 6000, "absent-mother", "absent-father"));
            FishGameplayEvents.Publish(Event(FishGameplayEventType.FishRenamed, id, 7000));
            FishGameplayEvents.Publish(Event(FishGameplayEventType.FishStageChanged, id, 8000));
            check(data.Memories.GetMemoriesOfType(FishMemoryType.Born, 1)[0].importance == 10, "birth importance");
            check(data.Memories.GetMemoriesOfType(FishMemoryType.Renamed, 1)[0].valence == FishMemoryValence.Neutral, "rename neutral");
            check(data.Memories.GetMemoriesOfType(FishMemoryType.StageChanged, 1)[0].importance == 7, "stage importance");
            check(data.Relationships.Count == 2 && data.Relationships.Get("absent-mother").familiarity == 2, "parent familiarity even without live parents");
            check(data.Memories.GetMemoriesRelatedToFish("absent-father", 10).Count == 1, "retrieve second parent");
            check(data.Memories.GetMemoriesRelatedToFish(null, 10).Count == 0 && data.Relationships.Get(null) == null, "missing IDs safe");
            check(fish.State.trust == trust && fish.State.hunger == hunger, "passive events leave gameplay state unchanged");
            var context = FishObservation.Capture(fish, 100);
            check(context.MemoryContext.ImportantMemories.Count == 3 && FishObservation.Capture(fish).MemoryContext == null, "bounded opt-in context");
            var detached = data.Memories.GetRecentMemories(1)[0]; detached.importance = 0;
            check(data.Memories.GetRecentMemories(1)[0].importance == 7 && data.Memories.GetRecentMemories(1)[0].recallCount == 0, "retrieval detached and does not recall");
            FishMemory recalled;
            check(data.Memories.TryRecall(detached.memoryId, out recalled) && recalled.recallCount == 1 && recalled.lastRecalledUnixMs > 0, "explicit recall recorded");
            data.Memories.SetCapacity(12); data.Relationships.SetCapacity(8);
            var envelope = new TankSaveData { schemaVersion = TankSave.CurrentSchemaVersion, fish = new List<FishSave> { TankSave.Capture(fish) } };
            var restored = JsonUtility.FromJson<TankSaveData>(JsonUtility.ToJson(envelope));
            check(restored.schemaVersion == 3, "schema 3 payload");
            Remove(fish); fish = Prepare(TankSave.Spawn(restored.fish[0])); data = fish.GetComponent<FishMemoryComponent>();
            check(fish.GetComponent<FishIdentity>().Id == id, "stable identity round trip");
            foreach (var type in new[] { FishMemoryType.Born, FishMemoryType.Renamed, FishMemoryType.StageChanged })
                check(data.Memories.GetMemoriesOfType(type, 1).Count == 1, type + " survives round trip");
            check(data.Memories.GetMemoriesOfType(FishMemoryType.StageChanged, 1)[0].recallCount == 1, "recall survives save");
            check(data.Memories.Capacity == 12 && data.Relationships.Capacity == 8, "capacity persists");
            check(data.Relationships.Get("absent-father").affinity == 1 && data.Relationships.Get("absent-mother").interactions == 1, "relationship round trip with dangling IDs");
            int count = data.Memories.Count; FishGameplayEvents.Publish(fed);
            check(data.Memories.Count == count, "replay suppressed after load");

            var partner = Spawn(); string partnerId = partner.GetComponent<FishIdentity>().Id;
            FishObservation.Capture(fish, 3);
            check(data.Relationships.Get(partnerId) == null, "proximity creates no friendship");
            var breeding = Event(FishGameplayEventType.FishBreedingCompleted, id, 9000, partnerId);
            FishGameplayEvents.Publish(breeding); FishGameplayEvents.Publish(breeding);
            check(data.Relationships.Get(partnerId).interactions == 1 && partner.GetComponent<FishMemoryComponent>().Relationships.Get(id).interactions == 1, "completed breeding mutual and deduplicated");
            for (int i = 1; i <= 30; i++) FishGameplayEvents.Publish(Event(FishGameplayEventType.FishBreedingCompleted, id, 9000 + i * 1000, partnerId));
            check(data.Relationships.Get(partnerId).affinity == 10 && data.Relationships.Get(partnerId).familiarity == 10, "relationship scores capped");
            var baby = Prepare(Object.Instantiate(fish.gameObject).GetComponent<FishController>());
            FishIdentity.GetOrAdd(baby).InitializeNew(FishCreationSource.Newborn, id, partnerId);
            var babyData = baby.GetComponent<FishMemoryComponent>(); string babyId = baby.GetComponent<FishIdentity>().Id;
            check(babyId != id && babyId != partnerId && babyData.Memories.Count == 0 && babyData.Relationships.Count == 0, "parent clone explicitly cleared");
            FishGameplayEvents.Publish(Event(FishGameplayEventType.FishBorn, babyId, 50000, id, partnerId));
            check(babyData.Memories.Count == 1 && babyData.Relationships.Count == 2, "newborn has only personal birth and parents");
            check(babyData.Relationships.Get("absent-mother") == null, "no inherited grandparent table");
            Remove(partner);
            check(babyData.Relationships.Get(partnerId).familiarity == 2 && FishObservation.Capture(baby, 3) != null, "deleted parent safe");
            var preview = Prepare(TankSave.Spawn(restored.fish[0], preview: true));
            FishGameplayEvents.Emit(FishGameplayEventType.FishFed, preview);
            var previewData = preview.GetComponent<FishMemoryComponent>();
            check(previewData.Memories.Count == 0 && previewData.Relationships.Count == 0 && TankSave.Capture(preview) == null && previewData.Export() == null, "preview excluded from memories and saves");
            FishIdentity.GetOrAdd(baby).InitializePreview();
            check(babyData.Memories.Count == 0 && babyData.Relationships.Count == 0, "preview clears cloned history");
            foreach (int version in new[] { 0, 1, 2 })
            {
                string json = "{\"schemaVersion\":" + version + ",\"fish\":[{\"species\":\"goldfish\",\"name\":\"old\",\"scale\":1" + (version == 2 ? ",\"fishId\":\"phase-one-id\"" : "") + "}]}";
                var old = JsonUtility.FromJson<TankSaveData>(json); var legacy = Prepare(TankSave.Spawn(old.fish[0]));
                var m = legacy.GetComponent<FishMemoryComponent>();
                check(m.Memories.Count == 0 && m.Relationships.Count == 0 && legacy.GetComponent<FishIdentity>().IsPersistent, "legacy " + version + " empty histories");
                if (version == 2) check(legacy.GetComponent<FishIdentity>().Id == "phase-one-id", "v2 identity retained");
                Remove(legacy);
            }
            var store = new FishMemoryStore(3);
            foreach (var type in new[] { FishGameplayEventType.FishBorn, FishGameplayEventType.FishRenamed, FishGameplayEventType.FishFed, FishGameplayEventType.FishStageChanged })
            { FishMemory memory; FishMemoryRules.TryBuild(Event(type, id, 1), out memory); store.Add(memory); }
            check(store.Count == 3 && store.GetMemoriesOfType(FishMemoryType.Renamed, 1).Count == 0 && store.GetMemoriesOfType(FishMemoryType.Born, 1).Count == 1, "evict low importance and protect birth");
            for (int i = 0; i < 250; i++)
            {
                FishGameplayEvents.Publish(Event(FishGameplayEventType.FishFed, id, 60000 + i));
                check(data.Memories.Count <= data.Memories.Capacity, "bounded insertion " + i);
            }
            check(data.Export().recentEvents.Count == FishMemoryRules.ReceiptCapacity, "receipts bounded");
            store.SetCapacity(1);
            check(store.Count == 1 && store.GetRecentMemories(1)[0].type == FishMemoryType.Born, "birth retained at capacity 1");
            var ties = new FishMemoryStore(2);
            foreach (int time in new[] { 3, 1, 2 }) { FishMemory memory; FishMemoryRules.TryBuild(Event(FishGameplayEventType.FishFed, id, time), out memory); ties.Add(memory); }
            check(ties.GetRecentMemories(2).All(x => x.timestampUnixMs >= 2), "oldest equal importance removed");
            var relations = new FishRelationshipStore(id, 2);
            relations.ObserveParent("parent", 1); relations.ObserveBreeding("old", 2); relations.ObserveBreeding("new", 3);
            check(relations.Count == 2 && relations.Get("parent") != null && relations.Get("old") == null, "bounded relationships protect parent");
            relations.Restore(new FishRelationship { otherFishId = null }); relations.ObserveParent(id, 4);
            check(relations.Count == 2, "invalid and self IDs ignored");
            var malformed = new FishMemoryStore(); malformed.Add(null); malformed.Add(new FishMemory());
            check(malformed.Count == 0, "invalid memory safe");
            for (int session = 0; session < 3; session++)
            {
                typeof(FishGameplayEvents).GetMethod("ResetStatics", Static).Invoke(null, null);
                for (int i = 0; i < 5; i++) FishMemoryRecorder.EnsureSubscribed();
                var delegates = (Delegate)bus.GetValue(null);
                check(delegates.GetInvocationList().Length == 1, "one recorder per simulated Play session");
                FishGameplayEvents.Publish(Event(FishGameplayEventType.FishFed, id, 70000 + session));
                check(((Delegate)bus.GetValue(null)).GetInvocationList().Length == 1, "publish does not multiply recorder");
            }
            int prior = data.Memories.Count;
            FishGameplayEvents.Publish(Event(FishGameplayEventType.FishFed, null, 90000));
            FishGameplayEvents.Publish(Event(FishGameplayEventType.FishFed, "missing", 90000));
            check(data.Memories.Count == prior, "unknown subjects ignored");
        }
        finally
        {
            SceneManager.SetActiveScene(original); EditorSceneManager.CloseScene(temp, true);
            FishController.All.Clear(); FishController.All.AddRange(all);
            FoodPellet.All.Clear(); FoodPellet.All.AddRange(food);
            bus.SetValue(null, listeners); owners.Clear(); foreach (var pair in previousOwners) owners.Add(pair.Key, pair.Value);
        }
        check(PlayerPrefs.GetString("pf_tank_v1", "") == save && original.isDirty == dirty, "player save and scene unchanged");
        return "PASS: " + passed + " memory/relationship checks. No player save writes; original scene restored.";
    }

    static FishGameplayEvent Event(FishGameplayEventType type, string id, long time, string related = null, string second = null) =>
        new FishGameplayEvent(type, id, related, timestampUnixMs: time, secondRelatedFishId: second);
    static FishController Spawn() => Prepare(TankSave.Spawn(new FishSave { species = "goldfish", name = "verification", scale = 1, hunger = 6, energy = 5, trust = 3 }));
    static FishController Prepare(FishController fish)
    {
        if (fish == null) throw new Exception("Spawn failed");
        if (fish.State == null) typeof(FishController).GetMethod("Awake", Instance).Invoke(fish, null);
        if (!FishController.All.Contains(fish)) FishController.All.Add(fish);
        return fish;
    }
    static void Remove(FishController fish) { FishController.All.Remove(fish); Object.DestroyImmediate(fish.gameObject); }
}
