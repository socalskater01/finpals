using UnityEngine;

// Uses the existing soft wander-target rejection hook. No forces, teleports, or fish state edits.
// This component belongs only to the Hatchery canvas and releases its rectangle on scene exit.
public sealed class MenuFishPresentation : MonoBehaviour
{
    RectTransform region;
    Camera tankCamera;
    readonly Vector3[] corners = new Vector3[4];
    Rect? applied;

    public void Focus(RectTransform quietRegion)
    {
        region = quietRegion;
        enabled = true;
        Apply();
    }

    void LateUpdate() { Apply(); }

    void Apply()
    {
        if (gameObject.scene.name != "Hatchery" || region == null) return;
        if (tankCamera == null) tankCamera = Camera.main;
        if (tankCamera == null) return;
        region.GetWorldCorners(corners);
        Vector2 lo = tankCamera.ScreenToWorldPoint(RectTransformUtility.WorldToScreenPoint(null, corners[0]));
        Vector2 hi = tankCamera.ScreenToWorldPoint(RectTransformUtility.WorldToScreenPoint(null, corners[2]));
        applied = Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
        FishController.KeepOut = applied;
    }

    void OnDisable()
    {
        if (applied.HasValue && FishController.KeepOut == applied) FishController.KeepOut = null;
        applied = null;
    }
}
