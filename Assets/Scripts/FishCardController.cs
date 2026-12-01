using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// Owns the menu canvas (pixel UI) and routes taps:
//   tap a fish -> full individual Details, after TankManager resolves gestures.
// The shared Tank shell owns page navigation and its focused Settings modal.
// Also ensures the UI plumbing (GraphicRaycaster + EventSystem) the menus need.
public class FishCardController : MonoBehaviour
{
    public static FishCardController Instance { get; private set; }

    [Tooltip("Extra world-units added to a fish's sprite radius to make tapping forgiving.")]
    public float extraHitRadius = 0.15f;

    FishState focusedFish;
    TankMenuShell menu;
    PlacementUI placement;
    Canvas menuCanvas;
    DecorationManager decorationManager;
    System.Action<Decoration> placementStarted;
    System.Action placementEnded;
    public TankMenuShell Menu => menu;
    public bool MenuOpen => (menu != null && menu.BlocksAquarium) || (placement != null && placement.IsOpen);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; }
    void Awake() { Instance = this; }

    void Start()
    {
        menuCanvas = PixelUI.CreateCanvas("MenuCanvas", 100);
        EnsureEventSystem();
        var safe = TankMenuStyle.Stretch("SafeArea", menuCanvas.transform);
        menuCanvas.gameObject.AddComponent<MenuSafeArea>().Bind(safe);
        menu = TankMenuShell.Layer<TankMenuShell>(safe, "TankMenu");
        menu.gameObject.SetActive(false);
        placement = TankMenuShell.Layer<PlacementUI>(safe, "Placement");
        decorationManager = DecorationManager.Instance;
        if (decorationManager != null)
        {
            placementStarted = d => { menu.CloseImmediately(); placement.Show(d); };
            placementEnded = () => placement.Hide();
            decorationManager.OnPlacementStarted += placementStarted;
            decorationManager.OnPlacementEnded += placementEnded;
        }
    }

    void OnDestroy()
    {
        if (decorationManager != null)
        {
            decorationManager.OnPlacementStarted -= placementStarted;
            decorationManager.OnPlacementEnded -= placementEnded;
        }
        if (Instance == this) Instance = null;
        if (menuCanvas != null)
        {
            if (Application.isPlaying) Destroy(menuCanvas.gameObject);
            else DestroyImmediate(menuCanvas.gameObject);
        }
    }

    public void OpenRoster()
    {
        if (menu == null) return;
        menu.Open(TankMenuShell.Page.Fish, focusedFish);
    }

    public void OpenDetails()
    {
        if (menu != null && focusedFish != null) menu.OpenDetails(focusedFish);
    }

    // UI (Button / TMP_InputField) needs an EventSystem to receive clicks & typing.
    public static void EnsureEventSystem()
    {
        if (EventSystem.current == null && Object.FindFirstObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
    }

    // Retained entry point for the existing newborn naming invitation.
    public void OpenCardFor(FishState fish)
    {
        if (menu == null || fish == null) return;
        // Preserve the check-in/task reporting previously performed by CardUI.Show.
        if (!menu.BlocksAquarium || focusedFish != fish) DailyTasks.Report("card");
        focusedFish = fish;
        if (!FishHatchReveal.ConsumeBirthInvitation(fish)) menu.OpenDetails(fish);
        DailyTasks.CheckFish(fish);
    }

    // True while the player is typing a new name (so TankManager suppresses the L key, etc.)
    public bool IsEditingName() => menu != null && menu.Details != null && menu.Details.IsEditingName;

    // There is no intermediary card. The existing MenuOpen/EventSystem path owns input.
    public bool PointerOverOpenCard() => false;

    public bool HandleWorldClick(Vector2 worldPoint)
    {
        if (menu == null) return false;
        if (MenuOpen) return true;
        FishController hit = PickFish(worldPoint);
        if (hit == null) return false;
        OpenCardFor(hit.State);
        return true;
    }

    FishController PickFish(Vector2 p)
    {
        FishController best = null; float bestD = float.MaxValue;
        foreach (FishController f in FishController.All)
        {
            var sr = f.GetComponent<SpriteRenderer>();
            float r = sr != null ? Mathf.Max(sr.bounds.extents.x, sr.bounds.extents.y) + extraHitRadius : 0.4f;
            float d = Vector2.Distance(p, (Vector2)f.transform.position);
            if (d <= r && d < bestD) { bestD = d; best = f; }
        }
        return best;
    }
}
