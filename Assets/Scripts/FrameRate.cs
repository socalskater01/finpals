using UnityEngine;

// Phones cap Unity games at 30 fps unless told otherwise; the tank looks much smoother at 60.
public static class FrameRate
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Apply()
    {
        if (Application.isMobilePlatform) Application.targetFrameRate = 60;
    }
}
