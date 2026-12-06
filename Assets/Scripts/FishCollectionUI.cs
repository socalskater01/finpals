using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Read-only book presentation. Preview Images never instantiate fish or create persistent identities.
public sealed class FishCollectionUI : MonoBehaviour
{
    public bool IsOpen {get;private set;}
    TankMenuScroll list;RectTransform detail;TMP_Text progress;FishCollectionKind category;string selected;
    int revision=-1,ownedHash;float refreshAt;readonly Button[] filters=new Button[3];
    public void Open()
    {
        gameObject.SetActive(true);IsOpen=true;if(list==null)Build();Refresh();
    }
    public void Close(){IsOpen=false;gameObject.SetActive(false);}
    void Build()
    {
        for(int i=0;i<3;i++)
        {
            int k=i;filters[i]=TankMenuStyle.Button("BookFilter"+i,transform,i*108,0,102,24,new[]{"SPECIES","VARIANTS","SPECIALS"}[i],()=>{category=(FishCollectionKind)k;selected=null;Refresh();},hitPadding:0);
        }
        progress=Label("BookProgress",transform,328,2,116,22,"",10);
        list=TankMenuScroll.Create(transform,0,32,158,140);
        detail=PixelUI.Rect("Entry",transform,168,32,276,140);
    }
    static TMP_Text Label(string name,Transform parent,float x,float y,float w,float h,string copy,int size=11)
    {
        var t=FishDetailsTypography.Label(name,parent,x,y,w,h,copy,TankMenuStyle.Text,size);
        t.richText=false;t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Ellipsis;return t;
    }
    public void Refresh()
    {
        if(list==null)return;var service=FishCollectionService.Ensure();var owned=service.Owned();revision=service.Revision;ownedHash=OwnedHash(owned);
        var entries=service.Entries.Where(e=>e.kind==category).ToArray();
        int discovered=entries.Count(e=>service.Data.discoveries.Any(d=>d.key==e.key));
        progress.text=service.ReadOnly?"SAVE UNAVAILABLE":discovered+" / "+entries.Length;
        for(int i=0;i<3;i++)
        {
            TankMenuStyle.Tab(filters[i],i==(int)category);int k=i;
            bool claim=service.Entries.Any(e=>(int)e.kind==k&&(CollectionRewards.EntryClaimable(service,e)||(e.kind==FishCollectionKind.Species&&CollectionRewards.SetClaimable(service,e.species))));
            filters[i].transform.Find("label").GetComponent<UnityEngine.UI.Text>().text=new[]{"SPECIES","VARIANTS","SPECIALS"}[i]+(claim?" •":"");
        }
        if(!entries.Any(e=>e.key==selected))selected=entries.FirstOrDefault()?.key;
        TankMenuStyle.ClearChildren(list.Content);
        foreach(var e in entries.Select((value,index)=>new{value,index}))
        {
            var entry=e.value;bool known=service.Data.discoveries.Any(d=>d.key==entry.key);
            var button=TankMenuStyle.Button("Entry"+e.index,list.Content,0,e.index*38,150,34,"",()=>{selected=entry.key;Refresh();},hitPadding:0);
            if(!known)DiscoveryPlaceholder.Create(button.transform,5,5,22,22);
            Label("EntryName",button.transform,known?5:33,3,known?140:112,14,known?entry.name:"Undiscovered",12);
            Label("EntryCount",button.transform,known?5:33,17,known?140:112,12,known?(entry.kind==FishCollectionKind.Variant?(SpeciesRegistry.Get()?.Find(entry.species)?.displayName??entry.species)+" · ":"")+"Owned "+owned.Count(entry.Matches):"",10);
            if(entry.key==selected)PixelUI.SetBoxColors(button.GetComponent<Image>(),TankMenuStyle.Selected,TankMenuStyle.Aqua);
            if(CollectionRewards.EntryClaimable(service,entry)||(entry.kind==FishCollectionKind.Species&&CollectionRewards.SetClaimable(service,entry.species)))
                SeaGlassUI.Fill("RewardDot",button.transform,139,5,6,6,TankMenuStyle.Gold,3);
        }
        list.SetHeight(entries.Length*38);
        if(!entries.Any(e=>e.key==selected))selected=entries.FirstOrDefault()?.key;
        TankMenuStyle.ClearChildren(detail);
        var chosen=entries.FirstOrDefault(e=>e.key==selected);if(chosen==null)return;
        var discovery=service.Data.discoveries.FirstOrDefault(d=>d.key==chosen.key);bool unlocked=discovery!=null;
        var genome=unlocked?discovery.appearance:chosen.preview;
        Label("DiscoveryName",detail,0,0,276,18,unlocked?chosen.name:"UNDISCOVERED",16);
        string rarity=FishRarityStyle.Label(genome.rarity);
        var rarityText=Label("DiscoveryRarity",detail,0,22,276,12,unlocked?rarity.ToUpperInvariant()+" · Owned "+owned.Count(chosen.Matches):"",12);
        rarityText.color=unlocked?FishRarityStyle.Accent(genome.rarity):TankMenuStyle.Muted;
        for(int stage=0;stage<3;stage++)
        {
            if(unlocked)Preview(detail,genome,stage,stage*91,34,84,42);
            else DiscoveryPlaceholder.Create(detail,stage*91,34,84,42);
            Label("StageLabel",detail,stage*91,78,84,12,new[]{"FRY","JUVENILE","ADULT"}[stage],10);
        }
        if(!unlocked){Label("DiscoveryHint",detail,0,112,276,25,"Discover this fish to learn more.",11);return;}
        string date=discovery.firstRecordedUnixMs>0?DateTimeOffset.FromUnixTimeMilliseconds(discovery.firstRecordedUnixMs).ToLocalTime().ToString("yyyy-MM-dd"):"Unknown";
        bool claimEntry=CollectionRewards.EntryClaimable(service,chosen);
        bool isSpecies=chosen.kind==FishCollectionKind.Species;
        bool claimSet=isSpecies&&CollectionRewards.SetClaimable(service,chosen.species);
        float infoW=claimEntry||claimSet?170:276;
        Label("FirstDiscovery",detail,0,94,infoW,12,(discovery.migrated?"First recorded ":"Discovered ")+date,11);
        Label("DiscoveryOrigin",detail,0,108,infoW,12,"First found: "+(discovery.origin==FishDiscoveryOrigin.Unknown?"Unknown":discovery.origin.ToString()),11);
        if(claimEntry)
        {
            var r=CollectionRewards.RewardFor(chosen);var key=chosen;
            TankMenuStyle.Button("ClaimEntry",detail,176,92,100,20,r.pearls>0?"CLAIM "+r.pearls+" PEARLS":"CLAIM "+r.shells+" SHELLS",()=>{CollectionRewards.ClaimEntry(service,key);Refresh();},positive:true,hitPadding:0);
        }
        if(isSpecies)
        {
            var (found,total)=CollectionRewards.SetProgress(service,chosen.species);
            if(total>0)
            {
                var setLabel=Label("SetProgress",detail,0,122,infoW,12,"Looks found: "+found+"/"+total+(found>=total?" · set complete":" · set +"+CollectionRewards.SetPearls+" pearls"),11);
                setLabel.color=found>=total?TankMenuStyle.Gold:TankMenuStyle.Muted;
            }
            if(claimSet)
            {
                var sp=chosen.species;
                TankMenuStyle.Button("ClaimSet",detail,176,116,100,20,"SET +"+CollectionRewards.SetPearls+" PEARLS",()=>{CollectionRewards.ClaimSet(service,sp);Refresh();},positive:true,hitPadding:0);
            }
        }
        if(!string.IsNullOrEmpty(chosen.hint))
        {
            var hint=Label("ParentHint",detail,0,122,276,18,chosen.hint,9);hint.textWrappingMode=TextWrappingModes.Normal;
        }
    }
    static int OwnedHash(System.Collections.Generic.List<FishGenome> genomes)
    {unchecked{int hash=17;foreach(var g in genomes)hash=hash*31+FishCollection.VariantKey(g).GetHashCode();return hash;}}
    void Update()
    {
        if(!IsOpen||Time.unscaledTime<refreshAt)return;refreshAt=Time.unscaledTime+1;
        var service=FishCollectionService.Ensure();if(service.Revision!=revision||OwnedHash(service.Owned())!=ownedHash)Refresh();
    }
    public static void Preview(Transform parent,FishGenome genome,int stage,float x,float y,float w,float h)
    {
        var species=SpeciesRegistry.Get()?.Find(genome.baseSpecies);var animation=species?.GetComponent<SwimAnimation>();
        var source=animation?.swimFrames?.FirstOrDefault();var catalog=species?.GetComponent<ModularFishVisual>()?.catalog?.ForStage(stage);
        var frame=source!=null&&!FishVisualSelection.IsLegacyFounder(genome)?catalog?.Find(genome.Visual,source):null;
        if(source==null)return;
        float scale=Mathf.Min(w/source.rect.width,h/source.rect.height);
        float ox=x+(w-source.rect.width*scale)/2,oy=y+(h-source.rect.height*scale)/2;
        for(int layer=0;layer<7;layer++)
        {
            bool fallback=frame==null||!frame.Complete(genome.Visual);
            var sprite=fallback?(layer==0?source:null):frame.fullOverride!=null?(layer==0?frame.fullOverride:null):catalog.LayerSprite(frame,layer,genome.Visual);
            if(sprite==null)continue;
            Vector2 offset=source.pivot-sprite.pivot;
            var rect=PixelUI.Rect("PreviewLayer"+stage+"_"+layer,parent,ox+offset.x*scale,oy+(source.rect.height-offset.y-sprite.rect.height)*scale,sprite.rect.width*scale,sprite.rect.height*scale);
            var image=rect.gameObject.AddComponent<Image>();image.sprite=sprite;image.raycastTarget=false;
            image.color=fallback||frame.fullOverride!=null?Color.white:catalog.content?.ColorFor(genome.Visual,layer)??Color.white;
        }
    }
}
