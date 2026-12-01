using System;
using System.IO;
using System.Security.Cryptography;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

// Editor/build-time integrity check only. Never changes runtime defaults or weights.
public sealed class FinpalsBrainReleaseLock : IPreprocessBuildWithReport
{
    public const string ManifestPath="BrainRelease/FINPALS-Brain-1.0/manifest.json";
    public int callbackOrder=>-1000;
    public void OnPreprocessBuild(BuildReport report)
    {
        try{Verify(true);}catch(Exception e){throw new BuildFailedException("FINPALS brain release lock: "+e.Message);}
    }
    [MenuItem("Tools/FINPALS/Verify Frozen Brain Release")]
    public static void Menu(){Verify(true);UnityEngine.Debug.Log("FINPALS-Brain-1.0 release integrity passed.");}
    public static string Hash(string path)
    {
        using(var stream=File.OpenRead(path))using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
    }
    public static int Verify(bool requireValidation)
    {
        var manifest=JObject.Parse(File.ReadAllText(ManifestPath));
        if((string)manifest["release"]!="FINPALS-Brain-1.0"||(int)manifest["features"]!=398)throw new Exception("Wrong release binding");
        if(requireValidation&&(string)manifest["status"]!="validated")throw new Exception("Final release verification has not passed");
        int checkedFiles=0;
        foreach(var item in ((JObject)manifest["files"]).Properties())
        {
            if(!File.Exists(item.Name)||Hash(item.Name)!=(string)item.Value)throw new Exception("Frozen file changed or missing: "+item.Name);
            checkedFiles++;
        }
        return checkedFiles;
    }
}
