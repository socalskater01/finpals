using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

// Development metadata only. Never part of a player save or a scoring decision.
public static class UtilityTeacherFreeze
{
    public const string Version = "FINPALS-Teacher-1.0";
    [Serializable] public sealed class Source { public string path, sha256; }
    [Serializable] public sealed class Record
    {
        public string teacherVersion, settingsVersion, observationSchemaVersion, memorySchemaVersion, relationshipSchemaVersion, settingsJson;
        public int saveSchemaVersion;
        public string[] supportedActions;
        public Source[] sources;
    }
    public static Record Read() => JsonUtility.FromJson<Record>(File.ReadAllText("Assets/Editor/FinpalsTeacherFreeze.json"));
    public static string Verify()
    {
        var r = Read();
        if (r.teacherVersion != Version || r.settingsJson.Trim() != JsonUtility.ToJson(new FishUtilitySettings())) throw new Exception("Frozen teacher settings/version changed.");
        using (var hash = SHA256.Create()) foreach (var source in r.sources)
            if (BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(source.path))).Replace("-", "") != source.sha256)
                throw new Exception("Frozen teacher source changed: " + source.path);
        if (!r.supportedActions.SequenceEqual(Enumerable.Range(1, 8).Select(i => ((FishActionType)i).ToString()))) throw new Exception("Frozen action vocabulary changed.");
        return "PASS: " + Version + "; " + r.sources.Length + " source hashes; settings, vocabulary and schema identifiers recorded.\n" + JsonUtility.ToJson(r, true);
    }
    [MenuItem("Tools/Tiny Tides/Teacher Freeze Report")]
    public static void Report() { Debug.Log(Verify()); }
}
