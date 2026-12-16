using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

// "Is the finger / mouse on a menu right now?" (2026-12-14)
// EventSystem.IsPointerOverGameObject() with no argument only knows about the MOUSE: on a phone a touch
// on a button answered "no", so the tap went through the menu and also moved the decoration behind it.
// This checks the mouse, every touch, and finally does a real UI raycast at the pointer (which also covers
// the frame the touch lands, before the input module has caught up).
public static class UIPointer
{
    static readonly List<RaycastResult> hits = new List<RaycastResult>();
    static PointerEventData data; static EventSystem dataOwner;

    static int cachedFrame = -1; static bool cached;

    public static bool OverUI()
    {
        if (Time.frameCount == cachedFrame) return cached;      // asked by every fish each frame: work it out once
        cachedFrame = Time.frameCount;
        return cached = Compute();
    }

    static bool Compute()
    {
        var es = EventSystem.current;
        if (es == null) return false;
        if (es.IsPointerOverGameObject()) return true;
        for (int i = 0; i < Input.touchCount; i++)
        {
            var t = Input.GetTouch(i);
            if (es.IsPointerOverGameObject(t.fingerId) || RaycastHits(es, t.position)) return true;
        }
        return RaycastHits(es, Input.mousePosition);
    }

    static bool RaycastHits(EventSystem es, Vector2 screen)
    {
        if (data == null || dataOwner != es) { data = new PointerEventData(es); dataOwner = es; }
        data.position = screen;
        hits.Clear();
        es.RaycastAll(data, hits);
        foreach (var h in hits) if (h.module is UnityEngine.UI.GraphicRaycaster) return true;   // menus only, never world objects
        return false;
    }
}
