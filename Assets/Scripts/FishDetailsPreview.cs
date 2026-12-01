using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// UI-only swim cycle: copies asset frames and color parameters, never a fish object.
// All generated color variants are owned by this view and released when it closes.
[RequireComponent(typeof(Image))]
public sealed class FishDetailsPreview : MonoBehaviour
{
    readonly List<Sprite> ownedSprites = new List<Sprite>();
    readonly List<Texture2D> ownedTextures = new List<Texture2D>();
    Sprite[] frames;
    FishGenome genome; FishVisualCatalog catalog;
    readonly Image[] layers=new Image[7];
    Vector2 lastSize;
    public bool UsesGenes=>catalog!=null&&genome!=null;
    Image image;
    float clock, fps;
    int shown = -1;
    public int FrameCount => frames != null ? frames.Length : 0;
    public int CurrentFrame => shown;

    public void Bind(FishState fish)
    {
        Release();
        image = GetComponent<Image>(); image.raycastTarget = false; image.preserveAspect = true;
        if (fish == null) return;
        var swim = fish.GetComponent<SwimAnimation>();
        var source = swim != null ? swim.swimFrames : null;
        if (source == null || source.Length == 0)
        {
            var renderer = fish.GetComponent<SpriteRenderer>();
            var species = fish.GetComponent<FishSpecies>();
            source = new[] { renderer != null && renderer.sprite != null ? renderer.sprite : species != null ? species.cardIcon : null };
        }
        genome=fish.GetComponent<FishGeneticsComponent>()?.Export();
        catalog=genome!=null&&genome.IsValid&&!FishVisualSelection.IsLegacyFounder(genome)?fish.GetComponent<ModularFishVisual>()?.catalog?.ForStage(fish.stage):null;
        var color = fish.GetComponent<FishRecolor>();
        float hue = color != null ? color.hueShift : 0;
        float saturation = color != null ? color.saturation : 1;
        float brightness = color != null ? color.brightness : 1;
        frames = new Sprite[source.Length];
        for (int i = 0; i < source.Length; i++) frames[i] = UsesGenes?source[i]:Tint(source[i], hue, saturation, brightness);
        fps = swim != null ? Mathf.Clamp(swim.frameFps * .65f, 3, 8) : 4;
        clock = 0; Advance(0);
    }
    Sprite Tint(Sprite source, float hue, float saturation, float brightness)
    {
        if (source == null || !source.texture.isReadable) return source;
        var rect = source.textureRect;
        var pixels = source.texture.GetPixels((int)rect.x, (int)rect.y, (int)rect.width, (int)rect.height);
        for (int i = 0; i < pixels.Length; i++)
        {
            var c = pixels[i]; if (c.a == 0) continue;
            Color.RGBToHSV(c, out float h, out float s, out float v);
            var tinted = Color.HSVToRGB(Mathf.Repeat(h + hue, 1), Mathf.Clamp01(s * saturation), v * brightness);
            tinted.a = c.a; pixels[i] = tinted;
        }
        var texture = new Texture2D((int)rect.width, (int)rect.height, TextureFormat.RGBA32, false)
        { name = "DetailsPreviewColor", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels(pixels); texture.Apply(false, true);
        var sprite = Sprite.Create(texture, new Rect(0, 0, rect.width, rect.height), new Vector2(.5f, .5f), source.pixelsPerUnit);
        sprite.name = "DetailsPreview_" + source.name;
        ownedTextures.Add(texture); ownedSprites.Add(sprite); return sprite;
    }
    void Update() { Advance(Time.unscaledDeltaTime); }
    public void Advance(float seconds)
    {
        if (frames == null || frames.Length == 0 || image == null) return;
        clock = Mathf.Repeat(clock + Mathf.Max(0, seconds), frames.Length / fps);
        int next = Mathf.Min(frames.Length - 1, (int)(clock * fps));
        if (shown == next) return;
        shown = next; image.sprite = frames[next]; DrawGenes();
    }
    void LateUpdate(){if(image!=null&&lastSize!=image.rectTransform.rect.size)DrawGenes();}
    void DrawGenes()
    {
        if(image==null||shown<0)return;
        lastSize=image.rectTransform.rect.size;
        var source=frames[shown];var frame=source!=null&&UsesGenes?catalog.Find(genome.Visual,source):null;
        bool authored=frame!=null&&frame.Complete(genome.Visual);
        image.enabled=!authored;
        for(int i=0;i<7;i++)
        {
            var sprite=!authored?null:frame.fullOverride!=null?(i==0?frame.fullOverride:null):catalog.LayerSprite(frame,i,genome.Visual);
            if(authored&&((i==4&&genome.Visual.pattern==FishPattern.Plain)||(i==6&&genome.Visual.effect==FishEffect.None)))sprite=null;
            if(sprite==null){if(layers[i]!=null)layers[i].gameObject.SetActive(false);continue;}
            if(layers[i]==null){var go=new GameObject("GenePreview"+i,typeof(RectTransform),typeof(Image));go.transform.SetParent(transform,false);layers[i]=go.GetComponent<Image>();layers[i].raycastTarget=false;}
            var view=layers[i];view.gameObject.SetActive(true);view.sprite=sprite;
            view.color=frame.fullOverride!=null?Color.white:catalog.content?.ColorFor(genome.Visual,i)??Color.white;
            float scale=Mathf.Min(lastSize.x/source.rect.width,lastSize.y/source.rect.height);
            Vector2 offset=source.pivot-sprite.pivot;
            PixelUI.Place(view.rectTransform,(lastSize.x-source.rect.width*scale)/2+offset.x*scale,
                (lastSize.y-source.rect.height*scale)/2+(source.rect.height-offset.y-sprite.rect.height)*scale,sprite.rect.width*scale,sprite.rect.height*scale);
        }
    }
    void OnDisable() { Release(); }
    void OnDestroy() { Release(); }
    void Release()
    {
        if (image != null) {image.sprite = null;image.enabled=true;}
        for(int i=0;i<layers.Length;i++)if(layers[i]!=null){layers[i].gameObject.SetActive(false);Dispose(layers[i].gameObject);layers[i]=null;}
        genome=null;catalog=null;
        foreach (var sprite in ownedSprites) Dispose(sprite);
        foreach (var texture in ownedTextures) Dispose(texture);
        ownedSprites.Clear(); ownedTextures.Clear(); frames = null; shown = -1;
    }
    static void Dispose(Object value) { if (Application.isPlaying) Destroy(value); else DestroyImmediate(value); }
}
