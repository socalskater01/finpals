using UnityEngine;

// THE TANK IS TWO SCREENS WIDE. The left half sits exactly where the old one-screen tank was; the
// right half (the reef side) joins on at its right edge. The camera shows one screen at a time and
// slides between them (TankPan: two-finger swipe). Fish, critters and decor live in the whole tank;
// taps, menus, merchants and visitors stay with what's on screen (Camera.main / EconomyHub.View).
//
//   Rect          the whole tank, in world units
//   HalfRect(i)   one screen-sized half (0 = left, 1 = right / reef side)
//   View          what the camera shows right now
//
// Outside the tank scene (title, hatchery) the tank is one screen, as before.
public static class TankSpace
{
    public const float HOME_X = 0f;                     // camera x when looking at the left half

    // the tank scene is two screens wide; the title screen and hatchery stay one screen
    static bool tankScene;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        tankScene = false;
        UnityEngine.SceneManagement.SceneManager.activeSceneChanged -= OnScene;
        UnityEngine.SceneManagement.SceneManager.activeSceneChanged += OnScene;
    }
    static void OnScene(UnityEngine.SceneManagement.Scene a, UnityEngine.SceneManagement.Scene b) => tankScene = b.name == "Tank";

    public static int Halves
    {
        get
        {
            if (!Application.isPlaying) return 1;
            if (!tankScene) tankScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Tank";
            return tankScene ? 2 : 1;
        }
    }
    public static bool Wide => Halves > 1;

    static Camera Cam => TankPan.Instance != null ? TankPan.Instance.Cam : Camera.main;

    // one screen of tank: the width the camera shows (480 game px on a 16:9 screen; wider phones see more)
    public static float ScreenWidth { get { var cam = Cam; return cam != null ? cam.orthographicSize * 2f * cam.aspect : 15f; } }

    static float HalfHeight { get { var cam = Cam; return cam != null ? cam.orthographicSize : 4.21875f; } }

    public static float Left => HOME_X - ScreenWidth * 0.5f;
    public static float Right => Left + ScreenWidth * Halves;
    public static float Width => ScreenWidth * Halves;
    public static float CenterX => (Left + Right) * 0.5f;
    public static float Bottom => -HalfHeight;
    public static float Top => HalfHeight;

    public static Rect Rect => Rect.MinMaxRect(Left, Bottom, Right, Top);
    public static Rect HalfRect(int i) => Rect.MinMaxRect(Left + ScreenWidth * i, Bottom, Left + ScreenWidth * (i + 1), Top);
    public static float HalfCenter(int i) => Left + ScreenWidth * (i + 0.5f);
    public static int HalfAt(float x) => Mathf.Clamp(Mathf.FloorToInt((x - Left) / Mathf.Max(0.01f, ScreenWidth)), 0, Halves - 1);

    // where the camera can go (its centre x)
    public static float CamMinX => HOME_X;
    public static float CamMaxX => HOME_X + ScreenWidth * (Halves - 1);

    public static Rect View => EconomyHub.View;

    // corners as Vector2 (handy for the lo / hi pattern used all over)
    public static Vector2 Lo => new Vector2(Left, Bottom);
    public static Vector2 Hi => new Vector2(Right, Top);
}
