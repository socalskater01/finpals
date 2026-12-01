using UnityEngine;
using UnityEngine.EventSystems;
using System.Collections.Generic;

// Central input. A press is classified once into exactly one gesture so they never
// collide:
//   drag (moved past a threshold)  -> swipe: trim a bed it started on, else wipe algae
//   hold (still, past holdTime)    -> call fish over + soothe
//   hold on a decoration (3 s)     -> pick it up: it follows the finger, floats down when let go
//   tap  (released, never moved)   -> tap-a-fish (card) / feed (top) / move a decoration / scatter-tap
public class TankManager : MonoBehaviour
{
    [Header("Food")]
    public GameObject foodPrefab;
    public float feedZoneTop = 0.86f;   // tap above this fraction of the screen height to feed

    [Header("Gestures")]
    public float holdTime = 0.6f;
    public int   scatterTaps = 3;
    public float rapidWindow = 1.0f;
    public float dragThresholdPixels = 12f;
    [Tooltip("Hold a decoration this long to pick it up and carry it around.")]
    public float decoHoldTime = 3f;

    [Header("Debug: log the state sentence")]
    public bool logStateSentences = true;
    public float logEvery = 4f;

    enum G { None, Drag, Hold, OverCard, Carry }
    G g = G.None;
    Decoration holdDeco;                         // the decoration the press started on (if any)
    Vector3 downScreen;
    Vector2 lastDragWorld;
    float pointerDownTime;
    bool isDown;
    float lastObservedStartle = float.NegativeInfinity;
    public PlayerInteractionObservation ObservePlayer(Vector2 fishPosition)
    {
        bool menu = (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) ||
            (FishCardController.Instance != null && FishCardController.Instance.MenuOpen) ||
            (DecorationManager.Instance != null && DecorationManager.Instance.Placing);
        bool active = isActiveAndEnabled && Application.isFocused && isDown && Input.GetMouseButton(0);
        var cam = Camera.main;
        Vector2? position = active && cam != null ? (Vector2?)cam.ScreenToWorldPoint(Input.mousePosition) : null;
        return PlayerInteractionObservation.FromGesture(Application.isFocused, active, menu || g == G.OverCard, position, fishPosition,
            active && g == G.Hold, Time.time - lastObservedStartle < 3f);
    }
    Seagrass dragBed;
    readonly List<float> recentTaps = new List<float>();
    float nextLogTime;
    readonly HashSet<FishState> soothedThisHold = new HashSet<FishState>();

    void Update()
    {
        var env = TankEnvironment.Instance;
        var cam = Camera.main;
        Vector2 mouseWorld = cam.ScreenToWorldPoint(Input.mousePosition);

        // placing a decoration: drags move it (PlacementUI) — no feeding / scattering / wiping
        if (DecorationManager.Instance != null && DecorationManager.Instance.Placing)
        {
            if (Input.GetMouseButtonDown(0) && env != null) env.MarkPlayerActive();
            isDown = false; g = G.None;
            return;
        }

        // Light toggle — suppressed while renaming so typing an "L" doesn't flip it.
        bool renaming = FishCardController.Instance != null && FishCardController.Instance.IsEditingName();
        if (Input.GetKeyDown(KeyCode.L) && env != null && !renaming) env.ToggleLight();

        if (Input.GetMouseButtonDown(0))
        {
            if (env != null) env.MarkPlayerActive();   // any tap (incl. UI) counts as activity / wakes lights

            // A tap that lands on UI (settings/buttons) must NOT feed / scatter / drag.
            bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (overUI) { isDown = false; g = G.None; }
            else
            {
                isDown = true;
                downScreen = Input.mousePosition;
                pointerDownTime = Time.time;
                lastDragWorld = mouseWorld;
                dragBed = null;
                g = (FishCardController.Instance != null && FishCardController.Instance.PointerOverOpenCard())
                    ? G.OverCard : G.None;
                holdDeco = g == G.None && DecorationManager.Instance != null && !(FishCardController.Instance != null && FishCardController.Instance.MenuOpen)
                    ? DecorationManager.Instance.PlacedAt(mouseWorld) : null;
            }
        }

        if (isDown && Input.GetMouseButton(0))
        {
            float movedPixels = Vector2.Distance(Input.mousePosition, downScreen);

            if (g == G.None)
            {
                if (movedPixels >= dragThresholdPixels)
                {
                    g = G.Drag;
                    holdDeco = null; HoldMeter.Hide();
                    Vector2 startWorld = cam.ScreenToWorldPoint(downScreen);
                    dragBed = TankUpkeep.Instance != null ? TankUpkeep.Instance.BedAt(startWorld) : null;
                    lastDragWorld = mouseWorld;
                    if (dragBed == null)
                    {
                        AudioManager.Instance?.PlayAlgaeWipe();   // swipe-to-clean sound (once per swipe)
                        TankUpkeep.Instance?.BeginWipe();
                    }
                    else TankUpkeep.Instance?.BeginTrim();
                }
                else if (holdDeco != null)
                {
                    // holding a decoration: charge up, then pick it up
                    float held = Time.time - pointerDownTime;
                    var top = (Vector2)holdDeco.transform.position + new Vector2(0f, holdDeco.halfHeight + 0.3f);
                    if (held >= 0.25f) HoldMeter.Show(top, (held - 0.25f) / Mathf.Max(0.01f, decoHoldTime - 0.25f));
                    if (held >= decoHoldTime)
                    {
                        HoldMeter.Hide();
                        g = G.Carry;
                        DecorationManager.Instance.PickUp(holdDeco);
                        AudioManager.Instance?.PlayButton();
                        lastDragWorld = mouseWorld;
                    }
                }
                else if (Time.time - pointerDownTime >= holdTime)
                {
                    g = G.Hold;
                    soothedThisHold.Clear();
                    DailyTasks.Report("call");
                    foreach (FishController f in FishController.All) f.ApproachPoint(mouseWorld);
                }
            }

            if (g == G.Carry && DecorationManager.Instance != null)
            {
                DecorationManager.Instance.CarryBy(mouseWorld - lastDragWorld);
                lastDragWorld = mouseWorld;
            }
            else if (g == G.Drag && TankUpkeep.Instance != null)
            {
                Vector2 d = mouseWorld - lastDragWorld;
                if (dragBed != null) TankUpkeep.Instance.TrimBed(dragBed, lastDragWorld, mouseWorld);
                else                 TankUpkeep.Instance.WipeAlgae(lastDragWorld, mouseWorld);
                lastDragWorld = mouseWorld;
            }
            else if (g == G.Hold)
            {
                foreach (FishController f in FishController.All)
                {
                    f.State.CalmTouch(Time.deltaTime);
                    ObserveSoothe(f.State, Time.deltaTime);
                }
            }
        }

        if (Input.GetMouseButtonUp(0))
        {
            bool cancelledHold = holdDeco != null && Time.time - pointerDownTime >= holdTime;   // let go before it lifted
            if (isDown && g == G.None && !cancelledHold)
            {
                // gifts, the golden visitor and Sheldon the merchant come first: they're the rare, exciting things
                bool consumed = GiftChest.TryTap(mouseWorld) || GoldenVisitor.TryTap(mouseWorld) || HermitMerchant.TryTap(mouseWorld)
                                || Jellyfish.TryTap(mouseWorld) || Snail.TryTap(mouseWorld);
                if (!consumed)
                    consumed = FishCardController.Instance != null &&
                               FishCardController.Instance.HandleWorldClick(mouseWorld);
                if (!consumed)
                {
                    float viewportY = cam.ScreenToViewportPoint(Input.mousePosition).y;
                    var deco = DecorationManager.Instance != null ? DecorationManager.Instance.PlacedAt(mouseWorld) : null;
                    if (viewportY >= feedZoneTop) DropFood(mouseWorld);
                    else if (deco != null)        DecorationManager.Instance.BeginPlacement(deco);   // tap it to move it
                    else                          { RegisterTap(mouseWorld); AudioManager.Instance?.PlayBubble(); }
                }
            }
            else if (g == G.OverCard && FishCardController.Instance != null)
            {
                FishCardController.Instance.HandleWorldClick(mouseWorld);
            }
            else if (g == G.Carry) DecorationManager.Instance?.Drop();   // let go: it floats to the bottom
            isDown = false; g = G.None; dragBed = null; holdDeco = null;
            HoldMeter.Hide();
        }

        if (logStateSentences && Time.time >= nextLogTime)
        {
            nextLogTime = Time.time + logEvery;
            foreach (FishController f in FishController.All)
                Debug.Log(StateSentence.Build(f));
        }
    }

    // Called only after CalmTouch: one experience per fish per hold, never per frame.
    void ObserveSoothe(FishState fish, float dt)
    {
        if (dt > 0f && soothedThisHold.Add(fish))
        {
            FishGameplayEvents.Emit(FishGameplayEventType.FishSoothed, fish);
            DailyTasks.ReportFish("soothe_fish", fish);
        }
    }

    void DropFood(Vector2 worldPos)
    {
        Instantiate(foodPrefab, worldPos, Quaternion.identity);   // plops in right where you tapped
        FishGameplayEvents.Publish(new FishGameplayEvent(FishGameplayEventType.PlayerDroppedFood));
        AudioManager.Instance?.PlayFeed();
    }

    void RegisterTap(Vector2 worldPos)
    {
        float now = Time.time;
        recentTaps.Add(now);
        recentTaps.RemoveAll(t => now - t > rapidWindow);
        if (recentTaps.Count >= scatterTaps)
        {
            foreach (FishController f in FishController.All) f.Scatter(worldPos);
            lastObservedStartle = now;
            recentTaps.Clear();
            AudioManager.Instance?.PlayScatter();
        }
    }
}
