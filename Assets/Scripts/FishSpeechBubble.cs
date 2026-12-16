using TMPro;
using UnityEngine;
using UnityEngine.UI;

// A dedicated non-interactive overlay; no existing canvas/scaler/font asset is edited.
public sealed class FishSpeechBubble : MonoBehaviour
{
    RectTransform rect, canvasRect;
    CanvasGroup group;
    TextMeshProUGUI label;
    Material speechMaterial;
    Transform fish;
    Camera worldCamera;
    FishDialogueSettings settings;
    double shown;
    float lifetime;
    Canvas ownerCanvas;
    float measuredWidth = -1, measuredHeight;
    public string FishId { get; private set; }
    public Rect ScreenRect { get; private set; }
    public TMP_Text Label => label;
    public bool Expired => fish == null || Time.unscaledTimeAsDouble - shown >= lifetime;
    public static FishSpeechBubble Create(RectTransform canvas, FishController subject, FishDialogueLine line, FishDialogueSettings settings)
    {
        var go = new GameObject("Fish thought", typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(canvas, false);
        var view = go.AddComponent<FishSpeechBubble>();
        view.rect = (RectTransform)go.transform; view.canvasRect = canvas; view.fish = subject.transform;
        view.worldCamera = Camera.main; view.settings = settings.Copy(); view.FishId = subject.GetComponent<FishIdentity>().Id;
        view.shown = Time.unscaledTimeAsDouble; view.lifetime = settings.Duration(line.Text);
        view.ownerCanvas = canvas.GetComponent<Canvas>();
        view.group = go.GetComponent<CanvasGroup>(); view.group.blocksRaycasts = false; view.group.interactable = false;
        view.rect.anchorMin = view.rect.anchorMax = Vector2.zero; view.rect.pivot = new Vector2(.5f, .5f);
        view.rect.localScale = Vector3.one;
        var theme = FinpalsUITheme.Current;
        var text = new GameObject("Speech", typeof(RectTransform)); text.transform.SetParent(go.transform, false);
        view.label = text.AddComponent<TextMeshProUGUI>();
        view.label.font = Resources.Load<TMP_FontAsset>("Fonts/Details/FinpalsDetailsBold SDF");
        view.label.fontSize = Mathf.Clamp(settings.supportFontSize, 32, 44); view.label.fontStyle = FontStyles.Normal;
        // Per-view material preserves the approved shared font and readable text over water.
        view.speechMaterial = new Material(view.label.fontSharedMaterial);
        view.speechMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, .12f);
        view.speechMaterial.SetColor(ShaderUtilities.ID_OutlineColor, theme.BackgroundPanel);
        view.label.fontSharedMaterial = view.speechMaterial;
        view.label.color = theme.TextPrimary; view.label.richText = false; view.label.raycastTarget = false;
        view.label.alignment = TextAlignmentOptions.Center; view.label.textWrappingMode = TextWrappingModes.Normal;
        view.label.overflowMode = TextOverflowModes.Overflow; view.label.text = line.Text;
        view.label.rectTransform.anchorMin = Vector2.zero; view.label.rectTransform.anchorMax = Vector2.one;
        view.label.rectTransform.offsetMin = new Vector2(20, 12); view.label.rectTransform.offsetMax = new Vector2(-20, -12);
        view.LateUpdate(); return view;
    }
    void OnDestroy(){if(speechMaterial!=null)Destroy(speechMaterial);}
    public static Rect Place(Vector2 anchor, Vector2 size, Rect safe, float gap)
    {
        size.x = Mathf.Min(size.x, safe.width); size.y = Mathf.Min(size.y, safe.height);
        float bottom = anchor.y + gap;
        if (bottom + size.y > safe.yMax) bottom = anchor.y - gap - size.y;
        return new Rect(Mathf.Clamp(anchor.x - size.x * .5f, safe.xMin, safe.xMax - size.x),
            Mathf.Clamp(bottom, safe.yMin, safe.yMax - size.y), size.x, size.y);
    }
    void LateUpdate()
    {
        if (rect == null || canvasRect == null) return;
        if (Expired || worldCamera == null) { Destroy(gameObject); return; }
        var point = worldCamera.WorldToScreenPoint(fish.position);
        if (point.z <= 0 || HatchCelebration.Active) { group.alpha = 0; return; }   // hidden during the hatch celebration
        float scale = Mathf.Max(.01f, ownerCanvas.scaleFactor);
        var safe = Screen.safeArea;
        float pad = Mathf.Max(8, settings.edgePadding) * scale;
        safe.xMin += pad; safe.xMax -= pad; safe.yMin += pad + settings.hudInset * scale; safe.yMax -= pad + settings.hudInset * scale;
        if (safe.width < 100 * scale || safe.height < 100 * scale) { group.alpha = 0; return; }
        float width = Mathf.Min(Mathf.Max(240, settings.bubbleWidth), safe.width / scale);
        if (width != measuredWidth) { measuredWidth = width; measuredHeight = Mathf.Max(64, label.GetPreferredValues(label.text, width - 40, 1000).y + 24); }
        ScreenRect = Place(point, new Vector2(width, measuredHeight) * scale, safe, 55 * scale);
        rect.sizeDelta = ScreenRect.size / scale; rect.anchoredPosition = ScreenRect.center / scale;
        rect.localScale = Vector3.one;
        float age = (float)(Time.unscaledTimeAsDouble - shown), fade = Mathf.Max(.05f, settings.fadeSeconds);
        group.alpha = Mathf.Clamp01(Mathf.Min(age / fade, (lifetime - age) / fade));
    }
}

[RequireComponent(typeof(CanvasRenderer))]
public sealed class FishSpeechTail : MaskableGraphic
{
    bool up;
    public bool Up { get => up; set { if (up != value) { up = value; SetVerticesDirty(); } } }
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear(); var r = rectTransform.rect; float baseY = up ? r.yMin : r.yMax, tipY = up ? r.yMax : r.yMin;
        vh.AddVert(new Vector3(r.xMin, baseY), color, Vector2.zero); vh.AddVert(new Vector3(r.xMax, baseY), color, Vector2.zero);
        vh.AddVert(new Vector3(r.center.x, tipY), color, Vector2.zero); vh.AddTriangle(0, 1, 2);
    }
}
