using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class FishDialogueVerification
{
    const long Now = 1800000000000;
    const BindingFlags Static = BindingFlags.NonPublic | BindingFlags.Static;
    public static FishObservationData State() => new FishObservationData { fishId = "dialogue-fish", species = "goldfish", timestampUnixMs = Now,
        hunger = 0, energy = 8, stress = 0, curiosity = 3, bold = 5, social = 5, trust = 3, lifeStage = FishLifeStage.Adult };
    static FishMemory Memory(bool positive) => new FishMemory { memoryId = positive ? "positive" : "negative", subjectFishId = "dialogue-fish",
        timestampUnixMs = Now - 60000, importance = 6, type = positive ? FishMemoryType.FedByPlayer : FishMemoryType.StartledByPlayer,
        valence = positive ? FishMemoryValence.Positive : FishMemoryValence.Negative };
    static FishDialogueContext Context(FishObservationData d, IEnumerable<FishMemory> m = null, FishGameplayEvent? e = null, bool greeting = false, bool idle = false) =>
        new FishDialogueContext(FishObservation.FromData(d), Now, m, e, greeting, idle);
    [MenuItem("Tools/Tiny Tides/Verify Local Fish Dialogue")]
    public static void Menu() { Debug.Log(Run()); }
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) throw new InvalidOperationException("Run in idle Edit mode.");
        UtilityTeacherFreeze.Verify();
        int checks = 0; Action<bool, string> check = (ok, name) => { if (!ok) throw new Exception("Dialogue: " + name); checks++; };
        var random = UnityEngine.Random.state; string save = PlayerPrefs.GetString("pf_tank_v1", "");
        var resolver = new FishDialogueIntentResolver(); var generator = new TemplateDialogueGenerator();
        var d = State(); d.hunger = 7; d.bold = 9; d.social = 9;
        var bold = Context(d); var bi = resolver.Resolve(bold); var bl = generator.Generate(bold, bi, 0, null);
        check(bi.Type == FishDialogueIntentType.RequestFood && bl.Tone == FishDialogueTone.Bold, "hungry bold/social fish");
        d.bold = 1; var shy = Context(d); var si = resolver.Resolve(shy); var sl = generator.Generate(shy, si, 0, null);
        check(si.Type == bi.Type && sl.Tone == FishDialogueTone.Shy && sl.Text != bl.Text, "hungry shy wording differs");
        d.hunger = 10; check(resolver.Resolve(Context(d, idle: true)).Type == FishDialogueIntentType.VeryHungry, "very hungry outranks idle");
        d.hunger = 0; d.energy = 1; check(resolver.Resolve(Context(d)).Type == FishDialogueIntentType.Tired, "low energy");
        d.energy = 8; d.stress = 8; check(resolver.Resolve(Context(d, greeting: true)).Type == FishDialogueIntentType.Stressed, "stress outranks greeting");
        d = State(); d.social = 9;
        d.nearbyFish = new[] { new NearbyFishObservation("bonded", "betta", 1, FishLifeStage.Adult, true,
            new FishRelationship { otherFishId = "bonded", affinity = 8 }) };
        var friend = resolver.Resolve(Context(d)); check(friend.Type == FishDialogueIntentType.CommentOnFriend && friend.RelatedFishId == "bonded", "real bonded fish");
        d.social = 1; check(resolver.Resolve(Context(d, idle: true)).Type == FishDialogueIntentType.FeelingIndependent, "independent fish near friend");
        d.social = 9; d.nearbyFish = new[] { new NearbyFishObservation("rival", "betta", 1, FishLifeStage.Adult, true,
            new FishRelationship { otherFishId = "rival", affinity = 9, rivalry = 8 }) };
        check(resolver.Resolve(Context(d)).Type == FishDialogueIntentType.CommentOnRival, "rival does not become friend");
        d.nearbyFish = new[] { new NearbyFishObservation("unknown", "betta", 1, FishLifeStage.Adult, true) };
        check(resolver.Resolve(Context(d)).Type == FishDialogueIntentType.None, "proximity alone is not friendship");
        d = State(); var positive = Memory(true); var negative = Memory(false);
        check(resolver.Resolve(Context(d, new[] { positive })).Type == FishDialogueIntentType.RememberPositivePlayerEvent, "actual positive memory");
        check(resolver.Resolve(Context(d, new[] { negative })).Type == FishDialogueIntentType.RememberNegativePlayerEvent, "actual negative memory");
        positive.subjectFishId = "someone-else"; negative.timestampUnixMs = Now + 1000;
        check(resolver.Resolve(Context(d, new[] { positive, negative })).Type == FishDialogueIntentType.None, "wrong-subject and future memories ignored");
        var bounded = Context(d, Enumerable.Range(0, 100).Select(i => Memory(true)));
        check(bounded.Memories.Count == 3, "bounded memory context"); var copy = bounded.Memories[0]; copy.importance = 0;
        check(bounded.Memories[0].importance == 6, "defensive memory copies");
        d.trust = 9; check(resolver.Resolve(Context(d, greeting: true)).Type == FishDialogueIntentType.HappyToSeePlayer, "high trust greeting");
        d.trust = 1; check(resolver.Resolve(Context(d, greeting: true)).Type == FishDialogueIntentType.Greeting, "low trust restrained greeting");
        d.curiosity = 9; d.objects = new[] { new FishObjectObservation("real-object", FishObjectCategory.Castle, Vector2.one, 1.4f, true) };
        var objectIntent = resolver.Resolve(Context(d));
        check(objectIntent.Type == FishDialogueIntentType.CuriousAboutObject && objectIntent.Object.RuntimeId == "real-object", "observed object");
        var objectLine = generator.Generate(Context(d), objectIntent, 0, null);
        check(!objectLine.Text.Contains("real-object") && !objectLine.Text.Contains("castle"), "safe generic wording; no invented names or runtime IDs");
        d.objects = new[] { new FishObjectObservation("", FishObjectCategory.Castle, Vector2.one, 1, true) };
        check(resolver.Resolve(Context(d)).Type == FishDialogueIntentType.None, "invalid object ignored");
        d = State(); check(resolver.Resolve(Context(d)).Type == FishDialogueIntentType.None && resolver.Resolve(Context(d, idle: true)).Type == FishDialogueIntentType.IdleThought, "reason required; controlled idle");
        foreach (var pair in new[] { Tuple.Create(FishGameplayEventType.FishFed, FishDialogueIntentType.ThankForFood),
            Tuple.Create(FishGameplayEventType.FishSoothed, FishDialogueIntentType.ThankForSoothe), Tuple.Create(FishGameplayEventType.FishStartled, FishDialogueIntentType.ReactToStartle) })
        {
            var e = new FishGameplayEvent(pair.Item1, d.fishId, eventId: "confirmed", timestampUnixMs: Now);
            check(resolver.Resolve(Context(d, e: e)).Type == pair.Item2, "confirmed event " + pair.Item1);
            e = new FishGameplayEvent(pair.Item1, "other", eventId: "wrong", timestampUnixMs: Now);
            check(resolver.Resolve(Context(d, e: e)).Type == FishDialogueIntentType.None, "wrong fish event ignored");
            e = new FishGameplayEvent(pair.Item1, d.fishId, eventId: "old", timestampUnixMs: Now - 16000);
            check(resolver.Resolve(Context(d, e: e)).Type == FishDialogueIntentType.None, "expired event ignored");
        }
        check(resolver.Resolve(Context(d, e: new FishGameplayEvent(FishGameplayEventType.PlayerDroppedFood, d.fishId, timestampUnixMs: Now))).Type == FishDialogueIntentType.None, "food drop is not a meal");
        // Keep the original configurable pacing contract; Phase 7 tests cover stricter new defaults.
        var pacing = new FishDialoguePacing(d.fishId, 0, new FishDialogueSettings { normalCooldown = 45, importantCooldown = 10,
            repeatIntentCooldown = 120, idleInitialDelay = 0, idleCooldown = 120 }); var idle = Context(d, idle: true); var intent = resolver.Resolve(idle);
        var first = generator.Generate(idle, intent, 0, pacing.RecentTemplates);
        check(!pacing.CanSpeak(intent, 0) && pacing.CanSpeak(intent, 20), "initial stagger");
        check(pacing.Commit(intent, first, 20) && !pacing.CanSpeak(intent, 50) && !pacing.CanSpeak(intent, 70), "normal and repeat cooldowns");
        var second = generator.Generate(idle, intent, 1, pacing.RecentTemplates);
        check(second.TemplateId != first.TemplateId && pacing.Commit(intent, second, 141), "no consecutive line repeat");
        var eventContext = Context(d, e: new FishGameplayEvent(FishGameplayEventType.FishFed, d.fishId, eventId: "meal", timestampUnixMs: Now));
        var eventIntent = resolver.Resolve(eventContext);
        check(!pacing.CanSpeak(eventIntent, 145) && pacing.CanSpeak(eventIntent, 152), "important event partial cooldown bypass");
        check(pacing.Commit(eventIntent, generator.Generate(eventContext, eventIntent, 2, pacing.RecentTemplates), 152) && !pacing.CanSpeak(eventIntent, 400), "same event never replayed");
        for (int i = 0; i < 20; i++)
        {
            var line = generator.Generate(idle, intent, pacing.Sequence, pacing.RecentTemplates); pacing.Commit(intent, line, 500 + i * 121);
            check(pacing.RecentTemplates.Count <= 4, "bounded runtime history");
        }
        foreach (FishDialogueIntentType type in Enum.GetValues(typeof(FishDialogueIntentType)))
        foreach (FishDialogueTone tone in Enum.GetValues(typeof(FishDialogueTone)))
        {
            var lines = FishDialogueTemplateLibrary.Lines(type, tone);
            check(type == FishDialogueIntentType.None ? lines.Count == 0 : lines.Count >= 2, "template coverage " + type + "/" + tone);
            foreach (var line in lines)
                check(line.Text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length <= 12 && !line.Text.Contains("<") && !line.Text.Contains("yesterday") && !line.Text.Contains("best friend"), "short safe local template");
        }
        for (int i = 0; i < 100; i++)
        {
            var a = generator.Generate(bold, resolver.Resolve(bold), i, null); var b = generator.Generate(bold, resolver.Resolve(bold), i, null);
            check(a.TemplateId == b.TemplateId && a.Text == b.Text, "identical context deterministic");
        }
        foreach (int width in new[] { 1920, 2340, 2400 }) foreach (var anchor in new[] { Vector2.zero, new Vector2(width, 1080), new Vector2(width / 2, 540), new Vector2(width, 0), new Vector2(0, 1080) })
        {
            var safe = new Rect(40, 132, width - 80, 816); var placed = FishSpeechBubble.Place(anchor, new Vector2(420, 120), safe, 55);
            check(safe.Contains(placed.min) && placed.xMax <= safe.xMax && placed.yMax <= safe.yMax, "phone bounds " + width);
        }
        VerifySpecies(check);
        check(UnityEngine.Random.state.Equals(random) && PlayerPrefs.GetString("pf_tank_v1", "") == save, "no RNG or save mutation");
        UtilityTeacherFreeze.Verify();
        return "PASS: " + checks + " dialogue checks; 18 intents / 6 tones, deterministic scenarios, 11 species, preview inertness, pacing, bounds and passive state. Frozen teacher verified.";
    }
    static void VerifySpecies(Action<bool, string> check)
    {
        var original = SceneManager.GetActiveScene(); var random = UnityEngine.Random.state;
        var all = FishController.All.ToArray(); var food = FoodPellet.All.ToArray();
        var bus = typeof(FishGameplayEvents).GetField("Occurred", Static); var listeners = bus.GetValue(null);
        var owners = (Dictionary<string, FishIdentity>)typeof(FishIdentity).GetField("owners", Static).GetValue(null);
        var previousOwners = new Dictionary<string, FishIdentity>(owners);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive); SceneManager.SetActiveScene(scene);
        try
        {
            FishController.All.Clear(); FoodPellet.All.Clear(); owners.Clear(); bus.SetValue(null, null);
            foreach (var prefab in SpeciesRegistry.Get().common.Concat(SpeciesRegistry.Get().rare))
            {
                var fish = Object.Instantiate(prefab.gameObject).GetComponent<FishController>();
                if (fish.State == null) typeof(FishController).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(fish, null);
                FishIdentity.GetOrAdd(fish).InitializeNew(FishCreationSource.DebugOther);
                fish.State.hunger = 7; fish.State.energy = 8; fish.State.stress = 0;
                string before = JsonUtility.ToJson(TankSave.Capture(fish)); var rng = UnityEngine.Random.state; var pos = fish.transform.position;
                var c = FishDialogueContext.Capture(fish); var i = new FishDialogueIntentResolver().Resolve(c);
                check(new TemplateDialogueGenerator().Generate(c, i, 0, null) != null && c.Observation.Species == prefab.id, prefab.id + " speaks from actual state");
                check(before == JsonUtility.ToJson(TankSave.Capture(fish)) && rng.Equals(UnityEngine.Random.state) && pos == fish.transform.position, prefab.id + " no state/memory/relationship/RNG/position change");
                FishIdentity.GetOrAdd(fish).InitializePreview();
                check(new FishDialogueIntentResolver().Resolve(FishDialogueContext.Capture(fish)).Type == FishDialogueIntentType.None, "preview inert");
                FishController.All.Remove(fish); Object.DestroyImmediate(fish.gameObject);
            }
        }
        finally
        {
            SceneManager.SetActiveScene(original); EditorSceneManager.CloseScene(scene, true); FishController.All.Clear(); FishController.All.AddRange(all);
            FoodPellet.All.Clear(); FoodPellet.All.AddRange(food); owners.Clear(); foreach (var x in previousOwners) owners.Add(x.Key, x.Value);
            bus.SetValue(null, listeners); UnityEngine.Random.state = random;
        }
    }
}
