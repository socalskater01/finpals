#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

// Photo mode's SHARE -> "Save Image" writes to the photo library, which iOS only allows with a
// usage description in Info.plist. Added to every iOS build (local and Unity Build Automation).
public static class PhotoSharePostBuild
{
    [PostProcessBuild(100)]
    public static void OnPostprocessBuild(BuildTarget target, string path)
    {
        if (target != BuildTarget.iOS) return;
        string plistPath = Path.Combine(path, "Info.plist");
        var plist = new PlistDocument();
        plist.ReadFromFile(plistPath);
        plist.root.SetString("NSPhotoLibraryAddUsageDescription", "Save photos of your tank to your photo library.");
        plist.WriteToFile(plistPath);
    }
}
#endif
