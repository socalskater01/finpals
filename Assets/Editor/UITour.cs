using System;
using System.Collections.Generic;
using UnityEngine;

// Editor-only: opens every menu in turn (in Play mode) so UIAudit can check its text and a screenshot
// can be taken. UITour.Count steps; UITour.Run(i) closes everything, opens step i and returns its name.
// Used with Step() when Play is frozen:  Run(i) -> step a few frames -> UIAudit.ScanText() -> capture.
public static class UITour
{
    static FishController AnyFish()
    {
        foreach (var f in FishController.All) if (f != null && f.State != null && f.State.stage >= 2) return f;
        foreach (var f in FishController.All) if (f != null) return f;
        return null;
    }
    static TankMenuShell Menu => FishCardController.Instance != null ? FishCardController.Instance.Menu : null;

    static readonly List<(string name, Action open)> steps = new List<(string, Action)>
    {
        ("expeditions", () => DivesUI.Open()),
        ("map", () => ExplorerMapUI.Open()),
        ("album", () => PostcardAlbum.Open()),
        ("satchel", () => SatchelUI.Open()),
        ("picker", () => DivePicker.Open(AnyFish())),
        ("menu_fish", () => Menu?.Open(TankMenuShell.Page.Fish)),
        ("tasks", () => Menu?.Open(TankMenuShell.Page.Tasks)),
        ("details", () => { var f = AnyFish(); if (f != null) Menu?.OpenDetails(f.State); }),
        ("collection", () => Menu?.Open(TankMenuShell.Page.Collection)),
        ("breeding", () => Menu?.Open(TankMenuShell.Page.Breeding)),
        ("settings", () => { Menu?.Open(TankMenuShell.Page.Fish); Menu?.OpenSettings(); }),
        ("card", () => { var f = AnyFish(); if (f != null) FishCardController.Instance?.OpenCardFor(f.State); }),
        ("guestbook", () => GuestbookUI.Open()),
        ("wardrobe", () => FishWardrobeUI.Open(AnyFish())),
        ("rating", () => TankRating.ShowDetails()),
        ("olive", () => { if (OliveMerchant.Active == null) OliveVisits.Instance?.SendNow(); }),
        ("sheldon", () => { if (HermitMerchant.Active == null) MerchantVisits.Instance?.SendNow(); }),
        ("photo_album", () => PhotoMode.Instance?.OpenAlbum()),
        ("bubble", () => TankBubbleMenu.Instance?.Open()),
    };

    // a shop tab is pressed a few frames after the shop opens (its buttons are built on open)
    static string pendingTab;
    public static void PressPendingTab()
    {
        if (pendingTab == null) return;
        foreach (var b in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None)) if (b.name == pendingTab) { b.onClick.Invoke(); break; }
        pendingTab = null;
    }

    public static int Count => steps.Count;
    public static string Name(int i) => steps[i].name;

    public static void CloseAll()
    {
        foreach (var d in UnityEngine.Object.FindObjectsByType<DiveScreen>(FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(d.gameObject);
        Menu?.CloseImmediately();
        FishCardController.Instance?.Menu?.CloseImmediately();
        if (OliveShopUI.Instance != null) OliveShopUI.Instance.Close();
        if (MerchantUI.Instance != null) MerchantUI.Instance.Close();
        EconomyDialog.Hide();
        if (PhotoMode.Instance != null) typeof(PhotoMode).GetMethod("CloseAlbum", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(PhotoMode.Instance, null);
        foreach (var g in UnityEngine.Object.FindObjectsByType<GuestbookUI>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(g.gameObject);
        foreach (var w in UnityEngine.Object.FindObjectsByType<FishWardrobeUI>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(w.gameObject);
    }

    public static string Run(int i)
    {
        CloseAll();
        try { steps[i].open(); return steps[i].name; }
        catch (Exception e) { return steps[i].name + " FAILED: " + e.Message; }
    }
}
