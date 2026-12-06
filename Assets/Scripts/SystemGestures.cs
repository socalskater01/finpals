using UnityEngine;

// Swiping the grass along the bottom of the screen kept closing the app on iPhone: an upward swipe
// from the bottom edge is the system "go home" gesture. Here the game asks iOS to DEFER the edge
// gestures: the first swipe from any edge goes to the game; to leave the app the player swipes
// from the edge a second time (the usual behaviour in games). The home bar also fades
// out (PlayerSettings hideHomeButton). Set at startup so it doesn't depend on Player Settings.
public static class SystemGestures
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Apply()
    {
#if UNITY_IOS && !UNITY_EDITOR
        UnityEngine.iOS.Device.deferSystemGesturesMode = UnityEngine.iOS.SystemGestureDeferMode.All;
        UnityEngine.iOS.Device.hideHomeButton = true;
#endif
    }
}
