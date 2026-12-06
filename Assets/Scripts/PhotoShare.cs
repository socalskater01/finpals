using System.Runtime.InteropServices;
using UnityEngine;

// Opens the phone's share sheet for a saved photo (iOS: UIActivityViewController, which also has
// "Save Image" to put it in Photos). Native side: Assets/Plugins/iOS/FinpalsShare.mm.
// Returns false where there's no share sheet (the editor, other platforms).
public static class PhotoShare
{
#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void _FinpalsShareImage(string path);
#endif

    public static bool Share(string path)
    {
        if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) return false;
#if UNITY_IOS && !UNITY_EDITOR
        _FinpalsShareImage(path);
        return true;
#else
        Debug.Log("[PhotoShare] would share " + path);
        return false;
#endif
    }
}
