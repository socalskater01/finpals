using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Sprites;

// Visual-only follower. Never changes the source sprite, animation, collider, transform or genes.
[DisallowMultipleComponent,RequireComponent(typeof(SpriteRenderer)),DefaultExecutionOrder(10000)]
public sealed class ModularFishVisual : MonoBehaviour
{
    public FishVisualCatalog catalog;
    public bool requireAuthoredContent;
    public bool UsingOriginalFallback {get;private set;}
    SpriteRenderer source;
    FishGeneticsComponent genetics;
    FishState state;
    FishVisualCatalog stageCatalog;
    GameObject visualRoot;
    SortingGroup group;
    readonly SpriteRenderer[] layers=new SpriteRenderer[7];
    MaterialPropertyBlock block;
    // Serialized ownership survives Instantiate(parent): the child's source is already suppressed.
    [SerializeField,HideInInspector] bool originalForceOff,ownsSource;
    bool initialized,hasGenes;
    public bool UsingLegacyArtwork {get;private set;}
    FishVisualGenes genes;
    Sprite lastFrame;
    FishVisualCatalog lastCatalog;
    FishVisualCatalog.Frame authored;
    static Material shared;
    static int users;
    static readonly Color[] palette={
        new Color32(255,164,45,255),new Color32(255,112,96,255),new Color32(247,115,169,255),new Color32(213,78,198,255),
        new Color32(148,107,237,255),new Color32(87,95,212,255),new Color32(63,133,237,255),new Color32(56,179,242,255),
        new Color32(74,228,232,255),new Color32(45,180,164,255),new Color32(80,192,100,255),new Color32(180,222,63,255),
        new Color32(255,213,83,255),new Color32(245,237,230,255),new Color32(49,52,91,255),new Color32(184,224,242,255)};
    static readonly int Tint=Shader.PropertyToID("_GeneTint"),Kind=Shader.PropertyToID("_GeneLayer"),Variant=Shader.PropertyToID("_GeneVariant"),Rect=Shader.PropertyToID("_GeneRect"),Authored=Shader.PropertyToID("_GeneAuthored"),Shimmer=Shader.PropertyToID("_GeneShimmer");
    public int RendererCount=>initialized?7:0;
    public SpriteRenderer Layer(int i)=>layers[i];
    public SortingGroup Group=>group;
    public bool UsesOverride=>authored!=null&&authored.fullOverride!=null;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics(){if(shared!=null)Destroy(shared);shared=null;users=0;}
    void OnEnable(){if(Application.isPlaying)Initialize();}
    void Start()
    {
        // Birth/load restore genes synchronously after Instantiate. Only migrate unset legacy/start fish afterwards.
        if(requireAuthoredContent){genetics=FishGeneticsComponent.Ensure(this);Synchronize();}
    }
    public void Initialize()
    {
        if(initialized)return;
        source=GetComponent<SpriteRenderer>();genetics=GetComponent<FishGeneticsComponent>();state=GetComponent<FishState>();
        if(source==null||genetics==null)return;
        var shader=Resources.Load<Shader>("GeneticsDebug/ModularFish");
        if(shader==null||!shader.isSupported){if(ownsSource)source.forceRenderingOff=originalForceOff;UsingOriginalFallback=true;return;} // Leave original renderer untouched when unavailable.
        // Generated children can be copied when a debug fish is cloned for breeding.
        for(int i=transform.childCount-1;i>=0;i--)
        {
            var child=transform.GetChild(i);
            if(child.name!="__FINPALS_GeneLayers")continue;
            child.gameObject.SetActive(false);Dispose(child.gameObject);
        }
        if(shared==null)shared=new Material(shader){name="FINPALS shared debug gene material",hideFlags=HideFlags.HideAndDontSave};
        users++;if(!ownsSource)originalForceOff=source.forceRenderingOff;ownsSource=true;block=new MaterialPropertyBlock();
        visualRoot=new GameObject("__FINPALS_GeneLayers"){hideFlags=HideFlags.DontSave};visualRoot.transform.SetParent(transform,false);
        group=visualRoot.AddComponent<SortingGroup>();
        for(int i=0;i<7;i++)
        {
            var go=new GameObject(((FishVisualLayer)i).ToString()){hideFlags=HideFlags.DontSave};go.transform.SetParent(visualRoot.transform,false);
            layers[i]=go.AddComponent<SpriteRenderer>();layers[i].sharedMaterial=shared;layers[i].sortingOrder=i;
        }
        initialized=true;Synchronize();
    }
    void LateUpdate(){Synchronize();}
    public void Synchronize()
    {
        if(!initialized){Initialize();return;}
        if(source==null||genetics==null)return;
        if(!genetics.TryGetVisual(out var current)||source.sprite==null)
        {Fallback();return;}
        stageCatalog=catalog!=null?catalog.ForStage(state!=null?state.stage:2):null;
        bool changed=!hasGenes||!Same(current,genes)||lastFrame!=source.sprite||lastCatalog!=stageCatalog;
        genes=current;hasGenes=true;
        if(changed){UsingLegacyArtwork=FishVisualSelection.IsLegacyFounder(genetics.Export());lastFrame=source.sprite;lastCatalog=stageCatalog;authored=stageCatalog!=null?stageCatalog.Find(genes,lastFrame):null;}
        if(UsingLegacyArtwork){Fallback();return;}
        if(requireAuthoredContent&&(catalog==null||stageCatalog==null||authored==null||!authored.Complete(genes)||
            (state!=null&&state.stage<=0&&catalog.fry==null)||(state!=null&&state.stage==1&&catalog.juvenile==null)))
        {Fallback();return;}
        UsingOriginalFallback=false;
        visualRoot.SetActive(source.enabled&&!originalForceOff);
        source.forceRenderingOff=true;
        group.sortingLayerID=source.sortingLayerID;group.sortingOrder=source.sortingOrder;
        for(int i=0;i<7;i++)
        {
            var r=layers[i];var sprite=source.sprite;
            bool enabled=true;int mode=0;
            if(authored!=null)
            {
                mode=1;
                if(authored.fullOverride!=null){sprite=authored.fullOverride;enabled=i==0;mode=2;}
                else {sprite=stageCatalog.LayerSprite(authored,i,genes);enabled=sprite!=null;}
            }
            if(i==6&&genes.effect==FishEffect.None)enabled=false;
            if(i==4&&genes.pattern==FishPattern.Plain)enabled=false;
            r.enabled=enabled;r.sprite=sprite;r.flipX=source.flipX;r.flipY=source.flipY;
            r.gameObject.layer=source.gameObject.layer;
            // Authored layers already contain the saved gene colors; retain fade alpha, not legacy RGB tint.
            r.color=authored!=null?new Color(1,1,1,source.color.a):source.color;r.maskInteraction=source.maskInteraction;r.spriteSortPoint=source.spriteSortPoint;
            // Keep each fish atomic in the tank sorting order; internal layer order stays 0..6.
            r.sortingLayerID=source.sortingLayerID;
            source.GetPropertyBlock(block); // Preserve depth haze; our shader ignores legacy hue-shift fields.
            block.SetColor(Tint,stageCatalog!=null&&stageCatalog.content!=null?stageCatalog.content.ColorFor(genes,i):ColorFor(genes,i));block.SetFloat(Kind,i);block.SetFloat(Authored,mode);
            block.SetFloat(Variant,i==4?(int)genes.pattern:i==5?(int)genes.eye:(int)genes.effect);
            if(sprite!=null)block.SetVector(Rect,DataUtility.GetOuterUV(sprite));
            block.SetFloat(Shimmer,sprite!=null&&sprite.pixelsPerUnit>=63f?1f:0f); // HD (64 PPU) art gets the Sunveil glint + veil light
            r.SetPropertyBlock(block);
        }
    }
    void Fallback(){UsingOriginalFallback=true;visualRoot.SetActive(false);source.forceRenderingOff=originalForceOff;}
    static Color ColorFor(FishVisualGenes g,int layer) => layer==0||layer==1?palette[g.bodyPalette]:layer==3?palette[g.finPalette]:layer==5?Color.white:palette[g.secondaryPalette];
    static bool Same(FishVisualGenes a,FishVisualGenes b)=>a.baseSpecies==b.baseSpecies&&a.specialSpecies==b.specialSpecies&&a.bodyPalette==b.bodyPalette&&a.secondaryPalette==b.secondaryPalette&&a.finPalette==b.finPalette&&a.pattern==b.pattern&&a.eye==b.eye&&a.effect==b.effect;
    void OnDisable(){Release();}
    void OnDestroy(){Release();}
    void Release()
    {
        if(!initialized)return;
        if(source!=null)source.forceRenderingOff=originalForceOff;
        if(visualRoot!=null){visualRoot.SetActive(false);Dispose(visualRoot);}
        initialized=false;ownsSource=false;hasGenes=false;lastFrame=null;authored=null;
        if(--users<=0){users=0;if(shared!=null)Dispose(shared);shared=null;}
    }
    static void Dispose(Object obj){if(Application.isPlaying)Destroy(obj);else DestroyImmediate(obj);}
}
