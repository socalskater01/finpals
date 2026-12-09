using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// FINPALS ONLINE: the one door to Unity Gaming Services for THE REEF and FRIENDS.
//
// Plain HTTPS (no UGS SDK packages: Packages/manifest.json belongs to the frozen brain release lock).
//  - Sign-in is anonymous (no account, no email); the session token is kept so the same player id
//    comes back next time.
//  - Everything shared goes through ONE Cloud Code script, "finpals" (CloudCode/finpals.js in the
//    repo), called with a single String parameter "req" = {"action": ..., ...}. The server checks
//    every request (preset captions/names only, size limits, daily gift limits, report counts), so
//    nobody can post text or swap a photo from a modified app.
//
// Keys: pf_ugs_session, pf_ugs_player, pf_online_name.
public sealed class FinpalsOnline : MonoBehaviour
{
    public const string ProjectId = "7c2f4361-5322-4623-b5d7-5ee013e07c3a";   // Unity Cloud project "pocketfish"
    public const string Script = "finpals";
    const string AUTH = "https://player-auth.services.api.unity.com/v1/authentication/";
    const string CODE = "https://cloud-code.services.api.unity.com/v1/projects/" + ProjectId + "/scripts/" + Script;
    const string K_SESSION = "pf_ugs_session", K_PLAYER = "pf_ugs_player", K_NAME = "pf_online_name";

    // Preset words only (the server checks these too): a friendly name like "BUBBLY OTTER".
    public static readonly string[] NameA = { "BUBBLY", "SUNNY", "SPARKLY", "SLEEPY", "HAPPY", "COZY", "BRAVE", "GIGGLY",
        "MISTY", "CORAL", "TIDAL", "LUCKY", "SNAPPY", "DREAMY", "ZIPPY", "GENTLE", "PEARLY", "GOLDEN", "MOSSY", "STARRY" };
    public static readonly string[] NameB = { "OTTER", "GUPPY", "TURTLE", "CRAB", "SEAHORSE", "OCTOPUS", "STARFISH", "SHRIMP",
        "PUFFER", "DOLPHIN", "WHALE", "SEAL", "BETTA", "GOLDFISH", "JELLY", "CLAM", "MANTA", "PENGUIN", "NARWHAL", "MINNOW" };

    // The only captions a REEF photo can have (index sent to the server). Keep in sync with finpals.js.
    public static readonly string[] Captions = { "", "MY FAVOURITE FISH!", "LOOK AT MY TANK!", "SO CUTE!", "NEW FRIEND!",
        "SNACK TIME!", "SLEEPY FISHIES", "PARTY IN THE TANK!", "MY PRETTIEST TANK", "SAY CHEESE!", "BEST BUDS",
        "OOH, SPARKLY!", "HAPPY FIN-VERSARY!", "LOOK WHO HATCHED!", "GOOD MORNING!", "GOOD NIGHT!" };

    static FinpalsOnline inst;
    public static FinpalsOnline I
    {
        get
        {
            if (inst != null) return inst;
            var go = new GameObject("FinpalsOnline");
            DontDestroyOnLoad(go);
            inst = go.AddComponent<FinpalsOnline>();
            return inst;
        }
    }

    string idToken;
    float tokenUntil;
    bool signingIn;

    public static string PlayerId => PlayerPrefs.GetString(K_PLAYER, "");
    public bool SignedIn => !string.IsNullOrEmpty(idToken) && Time.realtimeSinceStartup < tokenUntil;

    public static string MyName
    {
        get
        {
            string n = PlayerPrefs.GetString(K_NAME, "");
            if (!ValidName(n)) { n = RandomName(); PlayerPrefs.SetString(K_NAME, n); PlayerPrefs.Save(); }
            return n;
        }
        set { if (ValidName(value)) { PlayerPrefs.SetString(K_NAME, value); PlayerPrefs.Save(); } }
    }
    public static string RandomName() => NameA[UnityEngine.Random.Range(0, NameA.Length)] + " " + NameB[UnityEngine.Random.Range(0, NameB.Length)];
    public static bool ValidName(string n)
    {
        if (string.IsNullOrEmpty(n)) return false;
        var p = n.Split(' ');
        return p.Length == 2 && Array.IndexOf(NameA, p[0]) >= 0 && Array.IndexOf(NameB, p[1]) >= 0;
    }

    // ---- calling the server ------------------------------------------------------------------
    // done(ok, output, error): output is the script's "output" object; error is a short code
    // ("offline", "busy", or the script's own {"err": ...}) for the UI to turn into words.
    public void Call(string action, Dictionary<string, object> data, Action<bool, object, string> done)
    {
        var req = data != null ? new Dictionary<string, object>(data) : new Dictionary<string, object>();
        req["action"] = action;
        StartCoroutine(CallRoutine(MiniJson.Write(req), done, true));
    }

    IEnumerator CallRoutine(string reqJson, Action<bool, object, string> done, bool retry)
    {
        if (!SignedIn) yield return SignIn();
        if (!SignedIn) { done?.Invoke(false, null, "offline"); yield break; }
        var body = MiniJson.Write(new Dictionary<string, object> { { "params", new Dictionary<string, object> { { "req", reqJson } } } });
        using (var r = Post(CODE, body, true))
        {
            r.timeout = 25;
            yield return r.SendWebRequest();
            if (r.responseCode == 401 && retry) { idToken = null; yield return CallRoutine(reqJson, done, false); yield break; }
            if (r.result != UnityWebRequest.Result.Success)
            {
                string err = r.responseCode == 429 ? "busy" : r.result == UnityWebRequest.Result.ConnectionError ? "offline" : "server";
                if (r.responseCode != 0) Debug.LogWarning("[FinpalsOnline] " + r.responseCode + " " + Trim(r.downloadHandler?.text));
                done?.Invoke(false, null, err);
                yield break;
            }
            var output = MiniJson.Get(MiniJson.Parse(r.downloadHandler.text), "output");
            string e = MiniJson.Str(output, "err", null);
            done?.Invoke(e == null, output, e);
        }
    }

    // Anonymous sign-in, or the saved session (same player id as last time).
    IEnumerator SignIn()
    {
        if (signingIn) { while (signingIn) yield return null; yield break; }
        signingIn = true;
        string session = PlayerPrefs.GetString(K_SESSION, "");
        bool ok = false;
        if (!string.IsNullOrEmpty(session))
        {
            using (var r = Post(AUTH + "session-token", MiniJson.Write(new Dictionary<string, object> { { "sessionToken", session } }), false))
            {
                r.timeout = 15;
                yield return r.SendWebRequest();
                ok = r.result == UnityWebRequest.Result.Success && Accept(r.downloadHandler.text);
            }
        }
        if (!ok)
        {
            using (var r = Post(AUTH + "anonymous", "{}", false))
            {
                r.timeout = 15;
                yield return r.SendWebRequest();
                if (r.result == UnityWebRequest.Result.Success) Accept(r.downloadHandler.text);
                else Debug.LogWarning("[FinpalsOnline] sign-in failed: " + r.responseCode + " " + Trim(r.downloadHandler?.text));
            }
        }
        signingIn = false;
    }

    bool Accept(string json)
    {
        var o = MiniJson.Parse(json);
        string tok = MiniJson.Str(o, "idToken", null), ses = MiniJson.Str(o, "sessionToken", null), uid = MiniJson.Str(o, "userId", null);
        if (tok == null) return false;
        idToken = tok;
        tokenUntil = Time.realtimeSinceStartup + (float)MiniJson.Num(o, "expiresIn", 3600) - 120f;
        if (ses != null) PlayerPrefs.SetString(K_SESSION, ses);
        if (uid != null) PlayerPrefs.SetString(K_PLAYER, uid);
        PlayerPrefs.Save();
        return true;
    }

    UnityWebRequest Post(string url, string json, bool auth)
    {
        var r = new UnityWebRequest(url, "POST")
        {
            uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)),
            downloadHandler = new DownloadHandlerBuffer()
        };
        r.SetRequestHeader("Content-Type", "application/json");
        if (auth) r.SetRequestHeader("Authorization", "Bearer " + idToken);
        else r.SetRequestHeader("ProjectId", ProjectId);
        return r;
    }

    static string Trim(string s) => string.IsNullOrEmpty(s) ? "" : s.Length > 300 ? s.Substring(0, 300) : s;

    // ---- shared helpers for the screens -------------------------------------------------------
    public static string ErrorText(string err)
    {
        switch (err)
        {
            case "offline": return "CAN'T REACH THE REEF RIGHT NOW. CHECK YOUR INTERNET!";
            case "busy": return "THE REEF IS BUSY. TRY AGAIN IN A MOMENT!";
            case "too_soon": return "WAIT A LITTLE BEFORE SHARING ANOTHER PHOTO!";
            case "day_limit": return "THAT'S ENOUGH PHOTOS FOR TODAY. COME BACK TOMORROW!";
            case "no_code": return "NO PLAYER HAS THAT FRIEND CODE.";
            case "self": return "THAT'S YOUR OWN CODE!";
            case "already": return "YOU ALREADY DID THAT TODAY. TRY AGAIN TOMORROW!";
            case "not_friends": return "YOU'RE NOT FRIENDS ANY MORE.";
            case "full": return "THAT FRIEND LIST IS FULL.";
            case "gone": return "THAT PHOTO IS GONE.";
            case "no_tank": return "YOUR FRIEND HASN'T SHARED THEIR TANK YET.";
            default: return "SOMETHING WENT WRONG. TRY AGAIN!";
        }
    }

    // A PNG -> Texture2D with crisp pixels.
    public static Texture2D Png(byte[] bytes)
    {
        if (bytes == null || bytes.Length == 0) return null;
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        if (!t.LoadImage(bytes)) { Destroy(t); return null; }
        return t;
    }

    // Shrinks a screen-size picture to the tank's own pixel grid (480 wide), nearest-neighbour,
    // so an upload is small (~100 KB) and every art pixel stays one pixel.
    public static byte[] ToPixelGrid(Texture2D src, int targetW = 480)
    {
        int k = Mathf.Max(1, Mathf.RoundToInt(src.width / (float)targetW));
        int w = src.width / k, h = src.height / k;
        var dst = new Texture2D(w, h, TextureFormat.RGB24, false);
        var px = src.GetPixels32();
        var outPx = new Color32[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            outPx[y * w + x] = px[(y * k + k / 2) * src.width + x * k + k / 2];
        dst.SetPixels32(outPx); dst.Apply(false);
        var png = dst.EncodeToPNG();
        Destroy(dst);
        return png;
    }
}
