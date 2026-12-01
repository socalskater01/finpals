using UnityEditor;

// Editor-only menus; never included in player builds or ordinary collection navigation.
public static class FishCollectionDebug
{
    [MenuItem("Tools/FINPALS/Collection/Complete book (test only)")]
    static void Complete()
    {
        if(EditorUtility.DisplayDialog("Test collection completion","Mark all collection entries discovered? This changes only collection history, not fish or rewards.","Complete","Cancel"))FishCollectionService.Ensure().DebugComplete();
    }
    [MenuItem("Tools/FINPALS/Collection/Reset book (test only)")]
    static void Reset()
    {
        if(EditorUtility.DisplayDialog("Reset collection history","Erase collection history only? Owned fish will be rediscovered by the passive scan. Fish and tank saves remain unchanged.","Reset","Cancel"))FishCollectionService.Ensure().DebugReset();
    }
    [MenuItem("Tools/FINPALS/Collection/Complete book (test only)",true)]
    [MenuItem("Tools/FINPALS/Collection/Reset book (test only)",true)]
    static bool Enabled()=>EditorApplication.isPlaying&&!EditorApplication.isCompiling;
}
