using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
public static class ProductionOffspringActivation
{
    public static string Activate()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Edit mode required");
        Directory.CreateDirectory("TrainingRuns/Phase12E/prefabs-before");
        foreach(var guid in AssetDatabase.FindAssets("t:FishVisualCatalog",new[]{"Assets/Art/Offspring12C","Assets/Art/Offspring12D"}))
        {var c=AssetDatabase.LoadAssetAtPath<FishVisualCatalog>(AssetDatabase.GUIDToAssetPath(guid));foreach(var f in c.frames)f.RecordIntegrity();EditorUtility.SetDirty(c);}
        var list=SpeciesRegistry.Get().common.Concat(SpeciesRegistry.Get().rare).Where(s=>s!=null).ToArray();
        foreach(var s in list)
        {
            string path=AssetDatabase.GetAssetPath(s),backup="TrainingRuns/Phase12E/prefabs-before/"+s.id+".prefab";if(!File.Exists(backup))File.Copy(path,backup);
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                if(root.GetComponent<FishGeneticsComponent>()==null)root.AddComponent<FishGeneticsComponent>();
                var visual=root.GetComponent<ModularFishVisual>()??root.AddComponent<ModularFishVisual>();visual.catalog=AssetDatabase.LoadAssetAtPath<FishVisualCatalog>(OffspringContentBuilder.Root+"/Catalogs/"+s.id+".asset");visual.requireAuthoredContent=true;
                if(visual.catalog==null||visual.catalog.fry==null||visual.catalog.juvenile==null)throw new Exception("Incomplete catalogs "+s.id);
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        AssetDatabase.SaveAssets();return "Activated "+list.Length+" species";
    }
}
