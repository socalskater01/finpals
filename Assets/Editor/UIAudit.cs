using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

// Editor-only check for the menus (used while polishing): lists every visible button with its size and
// label, and flags labels that don't fit, aren't centred, or use an odd font size.
//   UIAudit.Scan()  -> a report of whatever screens are open right now (run in Play mode)
public static class UIAudit
{
    public static string Scan(bool onlyProblems = false)
    {
        var sb = new StringBuilder();
        var heights = new Dictionary<int, int>();
        foreach (var b in Object.FindObjectsByType<Button>(FindObjectsSortMode.None))
        {
            if (!b.gameObject.activeInHierarchy) continue;
            var rt = (RectTransform)b.transform;
            var w = rt.rect.width; var h = rt.rect.height;
            int hk = Mathf.RoundToInt(h); heights[hk] = heights.TryGetValue(hk, out var n) ? n + 1 : 1;
            var problems = new List<string>();
            var texts = b.GetComponentsInChildren<Text>();
            string label = "";
            foreach (var t in texts)
            {
                if (!t.gameObject.activeInHierarchy || string.IsNullOrEmpty(t.text)) continue;
                var tr = (RectTransform)t.transform;
                label += "'" + t.text.Replace("\n", " ") + "' fs" + t.fontSize + " ";
                float pw = t.preferredWidth;
                if (t.horizontalOverflow == HorizontalWrapMode.Overflow && pw > tr.rect.width + 0.5f) problems.Add("TEXT WIDER THAN ITS BOX (" + Mathf.Round(pw) + " > " + Mathf.Round(tr.rect.width) + ")");
                // does the text stick out of the button itself?
                var corners = new Vector3[4]; rt.GetWorldCorners(corners);
                var tc = new Vector3[4]; tr.GetWorldCorners(tc);
                float scale = rt.lossyScale.x;
                float textLeft, textRight;
                float cx = (tc[0].x + tc[2].x) * 0.5f;
                switch (t.alignment)
                {
                    case TextAnchor.UpperLeft: case TextAnchor.MiddleLeft: case TextAnchor.LowerLeft: textLeft = tc[0].x; textRight = tc[0].x + pw * scale; break;
                    case TextAnchor.UpperRight: case TextAnchor.MiddleRight: case TextAnchor.LowerRight: textRight = tc[2].x; textLeft = tc[2].x - pw * scale; break;
                    default: textLeft = cx - pw * scale * 0.5f; textRight = cx + pw * scale * 0.5f; break;
                }
                if (textLeft < corners[0].x - 0.5f * scale || textRight > corners[2].x + 0.5f * scale) problems.Add("TEXT STICKS OUT OF THE BUTTON");
                if (texts.Length == 1 && t.alignment != TextAnchor.MiddleCenter) problems.Add("ONLY LABEL NOT CENTRED (" + t.alignment + ")");
                // vertical centre of the text box vs the button
                float tMid = (tc[0].y + tc[2].y) * 0.5f, bMid = (corners[0].y + corners[2].y) * 0.5f;
                if (texts.Length == 1 && Mathf.Abs(tMid - bMid) > 0.75f * scale) problems.Add("LABEL OFF VERTICAL CENTRE BY " + ((tMid - bMid) / scale).ToString("0.#"));
                if (texts.Length == 1 && Mathf.Abs(cx - (corners[0].x + corners[2].x) * 0.5f) > 0.75f * scale && t.alignment == TextAnchor.MiddleCenter) problems.Add("LABEL OFF HORIZONTAL CENTRE");
            }
            if (onlyProblems && problems.Count == 0) continue;
            sb.AppendLine(Path(b.transform) + " [" + Mathf.Round(w) + "x" + Mathf.Round(h) + "] " + label + (problems.Count > 0 ? "  <<< " + string.Join("; ", problems) : ""));
        }
        sb.Append("heights:");
        foreach (var kv in heights) sb.Append(" " + kv.Key + "px x" + kv.Value);
        return sb.ToString();
    }

    static string Path(Transform t)
    {
        string p = t.name;
        for (int i = 0; i < 3 && t.parent != null; i++) { t = t.parent; p = t.name + "/" + p; }
        return p;
    }
}
