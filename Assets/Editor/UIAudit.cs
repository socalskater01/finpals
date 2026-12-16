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

    // EVERY text on screen (not just button labels): does it fit its own box, and does it stay inside
    // the panel / row / card box it sits in? Covers uGUI Text and TextMeshPro.
    public static string ScanText()
    {
        var sb = new StringBuilder();
        int n = 0;
        foreach (var t in Object.FindObjectsByType<Text>(FindObjectsSortMode.None))
        {
            if (!t.gameObject.activeInHierarchy || string.IsNullOrEmpty(t.text) || t.color.a < 0.05f) continue;
            var tr = (RectTransform)t.transform;
            float s = tr.lossyScale.x; if (s <= 0) continue;
            var c = new Vector3[4]; tr.GetWorldCorners(c);
            float pw = t.horizontalOverflow == HorizontalWrapMode.Overflow ? t.preferredWidth : Mathf.Min(t.preferredWidth, tr.rect.width);
            float ph = t.verticalOverflow == VerticalWrapMode.Overflow ? LayoutUtility.GetPreferredHeight(tr) : tr.rect.height;
            float l, r;
            switch (t.alignment)
            {
                case TextAnchor.UpperLeft: case TextAnchor.MiddleLeft: case TextAnchor.LowerLeft: l = c[0].x; r = c[0].x + pw * s; break;
                case TextAnchor.UpperRight: case TextAnchor.MiddleRight: case TextAnchor.LowerRight: r = c[2].x; l = c[2].x - pw * s; break;
                default: { float m = (c[0].x + c[2].x) * 0.5f; l = m - pw * s * 0.5f; r = m + pw * s * 0.5f; break; }
            }
            float top = c[1].y, bot = c[1].y - ph * s;
            if (t.alignment == TextAnchor.MiddleLeft || t.alignment == TextAnchor.MiddleCenter || t.alignment == TextAnchor.MiddleRight)
            { float m = (c[0].y + c[1].y) * 0.5f; top = m + ph * s * 0.5f; bot = m - ph * s * 0.5f; }
            var problems = new List<string>();
            if (t.resizeTextForBestFit)
            {
                // best fit shrinks the text to its box; a problem only if some characters still don't show
                var gen = t.cachedTextGenerator;
                if (gen.characterCountVisible < t.text.Replace(" ", "").Length && gen.characterCountVisible < t.text.Length) problems.Add("CUT OFF EVEN AT SMALLEST SIZE");
                pw = Mathf.Min(pw, tr.rect.width); ph = Mathf.Min(ph, tr.rect.height);
            }
            else if (t.horizontalOverflow == HorizontalWrapMode.Overflow && pw > tr.rect.width + 1f) problems.Add("WIDER THAN ITS BOX " + Mathf.Round(pw) + ">" + Mathf.Round(tr.rect.width));
            if (t.verticalOverflow == VerticalWrapMode.Overflow && ph > tr.rect.height + 2f && t.horizontalOverflow == HorizontalWrapMode.Wrap) problems.Add("TALLER THAN ITS BOX " + Mathf.Round(ph) + ">" + Mathf.Round(tr.rect.height));
            var box = Container(tr);
            if (box != null)
            {
                var bc = new Vector3[4]; box.GetWorldCorners(bc);
                float slack = 1f * s;
                if (l < bc[0].x - slack || r > bc[2].x + slack) problems.Add("STICKS OUT OF " + box.name + " by " + Mathf.Round(Mathf.Max(bc[0].x - l, r - bc[2].x) / s) + "px");
                if (t.horizontalOverflow == HorizontalWrapMode.Wrap && bot < bc[0].y - slack * 2) problems.Add("RUNS OFF THE BOTTOM OF " + box.name);
            }
            if (problems.Count == 0) continue;
            n++;
            sb.AppendLine(Path(t.transform) + " '" + Short(t.text) + "'  <<< " + string.Join("; ", problems));
        }
        foreach (var t in Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None))
        {
            if (!t.gameObject.activeInHierarchy || string.IsNullOrEmpty(t.text) || t.color.a < 0.05f) continue;
            if (t.GetComponentInParent<Canvas>() == null) continue;
            var tr = t.rectTransform;
            t.ForceMeshUpdate();
            var b = t.textBounds;
            if (b.size.x <= 0) continue;
            var problems = new List<string>();
            if (b.max.x > tr.rect.xMax + 1f || b.min.x < tr.rect.xMin - 1f) problems.Add("WIDER THAN ITS BOX " + Mathf.Round(b.size.x) + ">" + Mathf.Round(tr.rect.width));
            if (b.max.y > tr.rect.yMax + 2f || b.min.y < tr.rect.yMin - 2f) problems.Add("TALLER THAN ITS BOX " + Mathf.Round(b.size.y) + ">" + Mathf.Round(tr.rect.height));
            if (problems.Count == 0) continue;
            n++;
            sb.AppendLine("[TMP] " + Path(t.transform) + " '" + Short(t.text) + "'  <<< " + string.Join("; ", problems));
        }
        return n + " text problems\n" + sb;
    }

    static string Short(string s) { s = s.Replace("\n", " "); return s.Length > 40 ? s.Substring(0, 40) + "..." : s; }

    // the box a label sits in: the nearest parent drawn as a PixelUI box (it has a "bg" child) or a panel
    static RectTransform Container(RectTransform t)
    {
        for (var p = t.parent; p != null; p = p.parent)
        {
            if (p.GetComponent<Canvas>() != null) return null;
            if (p.GetComponent<RectMask2D>() != null || p.GetComponent<Mask>() != null) return null;   // scrolling content: clipped by its window
            if (p.Find("bg") != null || p.name == "Panel") return p as RectTransform;
        }
        return null;
    }

    static string Path(Transform t)
    {
        string p = t.name;
        for (int i = 0; i < 3 && t.parent != null; i++) { t = t.parent; p = t.name + "/" + p; }
        return p;
    }
}
