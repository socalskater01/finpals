using System.Collections.Generic;
using System.Globalization;
using System.Text;

// A small JSON reader/writer for the online features (THE REEF, FRIENDS). JsonUtility can't read
// free-form objects, and no extra packages may be added (Packages/manifest.json is part of the
// frozen brain release lock). Objects -> Dictionary<string, object>, arrays -> List<object>,
// numbers -> double, plus string / bool / null.
public static class MiniJson
{
    public static object Parse(string json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        int i = 0;
        try { return Value(json, ref i); } catch { return null; }
    }

    public static string Write(object v) { var sb = new StringBuilder(); Emit(sb, v); return sb.ToString(); }

    // ---- reading helpers (null-safe) ----------------------------------------------------------
    public static Dictionary<string, object> Obj(object o, string key = null)
    {
        if (key != null) o = Get(o, key);
        return o as Dictionary<string, object>;
    }
    public static List<object> Arr(object o, string key) => Get(o, key) as List<object>;
    public static object Get(object o, string key) => o is Dictionary<string, object> d && d.TryGetValue(key, out var v) ? v : null;
    public static string Str(object o, string key, string fallback = "") => Get(o, key) is string s ? s : fallback;
    public static double Num(object o, string key, double fallback = 0) => Get(o, key) is double n ? n : fallback;
    public static bool Bool(object o, string key) => Get(o, key) is bool b && b;

    // ---- parser --------------------------------------------------------------------------------
    static object Value(string s, ref int i)
    {
        Skip(s, ref i);
        char c = s[i];
        if (c == '{') return Object(s, ref i);
        if (c == '[') return Array(s, ref i);
        if (c == '"') return String(s, ref i);
        if (c == 't') { i += 4; return true; }
        if (c == 'f') { i += 5; return false; }
        if (c == 'n') { i += 4; return null; }
        return Number(s, ref i);
    }

    static Dictionary<string, object> Object(string s, ref int i)
    {
        var d = new Dictionary<string, object>();
        i++;
        Skip(s, ref i);
        if (s[i] == '}') { i++; return d; }
        while (true)
        {
            Skip(s, ref i);
            string k = String(s, ref i);
            Skip(s, ref i); i++;                      // ':'
            d[k] = Value(s, ref i);
            Skip(s, ref i);
            if (s[i] == ',') { i++; continue; }
            i++; return d;                            // '}'
        }
    }

    static List<object> Array(string s, ref int i)
    {
        var l = new List<object>();
        i++;
        Skip(s, ref i);
        if (s[i] == ']') { i++; return l; }
        while (true)
        {
            l.Add(Value(s, ref i));
            Skip(s, ref i);
            if (s[i] == ',') { i++; continue; }
            i++; return l;                            // ']'
        }
    }

    static string String(string s, ref int i)
    {
        var sb = new StringBuilder();
        i++;                                          // opening quote
        while (true)
        {
            char c = s[i++];
            if (c == '"') return sb.ToString();
            if (c != '\\') { sb.Append(c); continue; }
            char e = s[i++];
            switch (e)
            {
                case 'n': sb.Append('\n'); break;
                case 't': sb.Append('\t'); break;
                case 'r': sb.Append('\r'); break;
                case 'b': sb.Append('\b'); break;
                case 'f': sb.Append('\f'); break;
                case 'u': sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber)); i += 4; break;
                default: sb.Append(e); break;
            }
        }
    }

    static double Number(string s, ref int i)
    {
        int start = i;
        while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
        return double.Parse(s.Substring(start, i - start), CultureInfo.InvariantCulture);
    }

    static void Skip(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

    // ---- writer --------------------------------------------------------------------------------
    static void Emit(StringBuilder sb, object v)
    {
        switch (v)
        {
            case null: sb.Append("null"); return;
            case string str: Quote(sb, str); return;
            case bool b: sb.Append(b ? "true" : "false"); return;
            case IDictionary<string, object> d:
            {
                sb.Append('{'); bool first = true;
                foreach (var kv in d) { if (!first) sb.Append(','); first = false; Quote(sb, kv.Key); sb.Append(':'); Emit(sb, kv.Value); }
                sb.Append('}'); return;
            }
            case System.Collections.IEnumerable list:
            {
                sb.Append('['); bool first = true;
                foreach (var x in list) { if (!first) sb.Append(','); first = false; Emit(sb, x); }
                sb.Append(']'); return;
            }
            case float f: sb.Append(f.ToString("R", CultureInfo.InvariantCulture)); return;
            case double dd: sb.Append(dd.ToString("R", CultureInfo.InvariantCulture)); return;
            default: sb.Append(System.Convert.ToString(v, CultureInfo.InvariantCulture)); return;
        }
    }

    static void Quote(StringBuilder sb, string s)
    {
        sb.Append('"');
        foreach (char c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
    }
}
