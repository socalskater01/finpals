using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEditor;
using Newtonsoft.Json;
using Object=UnityEngine.Object;

public sealed class OffspringContentGallery : EditorWindow
{
    Vector2 scroll;int speciesFilter,tierFilter;
    [MenuItem("Tools/FINPALS/Genetics/Curated offspring gallery")]
    public static void Open(){GetWindow<OffspringContentGallery>("Offspring Gallery");}
    void OnGUI()
    {
        var content=OffspringContentBuilder.Content;var catalog=OffspringContentBuilder.Catalog;
        if(content==null||catalog==null){EditorGUILayout.HelpBox("Build curated offspring content first.",MessageType.Info);return;}
        var species=SpeciesRegistry.Get().common.Concat(SpeciesRegistry.Get().rare).Where(s=>s!=null).ToArray();
        EditorGUILayout.LabelField("FINPALS • Curated offspring",EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Content preview only — does not spawn fish, change genes or save data.");
        speciesFilter=EditorGUILayout.Popup("Species",Mathf.Min(speciesFilter,species.Length),new[]{"All species"}.Concat(species.Select(s=>s.id)).ToArray());
        tierFilter=EditorGUILayout.Popup("Rarity",tierFilter,new[]{"All","Common","Uncommon","Rare","Ultra-Rare","Special"});
        if(GUILayout.Button("Export labeled gallery + validate content"))Export();
        scroll=EditorGUILayout.BeginScrollView(scroll);
        foreach(var s in species)
        {
            if(speciesFilter>0&&s!=species[speciesFilter-1])continue;
            EditorGUILayout.LabelField(s.displayName,EditorStyles.boldLabel);
            foreach(var recipe in content.recipes)
            {
                if(!string.IsNullOrEmpty(recipe.specialSpecies)&&s.id!="goldfish")continue;
                if(tierFilter>0&&recipe.tier!=new[]{"","Common","Uncommon","Rare","Ultra-Rare","Special"}[tierFilter])continue;
                var genes=recipe.Genome(s.id).Visual;var source=s.GetComponent<SwimAnimation>().swimFrames[0];var frame=catalog.Find(genes,source);
                var rect=GUILayoutUtility.GetRect(180,110,GUILayout.ExpandWidth(false));
                if(frame!=null)Draw(rect,catalog,frame,genes);
                EditorGUILayout.LabelField(recipe.name+" · "+recipe.tier);
            }
        }
        EditorGUILayout.EndScrollView();
    }
    static void Draw(Rect box,FishVisualCatalog catalog,FishVisualCatalog.Frame frame,FishVisualGenes genes)
    {
        for(int i=0;i<7;i++)
        {
            if(i==4&&genes.pattern==FishPattern.Plain||i==6&&genes.effect==FishEffect.None)continue;
            var sprite=frame.fullOverride!=null?(i==0?frame.fullOverride:null):catalog.LayerSprite(frame,i,genes);if(sprite==null)continue;
            float scale=Mathf.Min(3,Mathf.Min(box.width/frame.source.rect.width,box.height/frame.source.rect.height));
            var offset=frame.source.pivot-sprite.pivot;
            Rect at=new Rect(box.center.x-frame.source.rect.width*scale/2+offset.x*scale,box.center.y+frame.source.rect.height*scale/2-(offset.y+sprite.rect.height)*scale,sprite.rect.width*scale,sprite.rect.height*scale);
            var r=sprite.textureRect;GUI.color=frame.fullOverride!=null?Color.white:catalog.content.ColorFor(genes,i);
            GUI.DrawTextureWithTexCoords(at,sprite.texture,new Rect(r.x/sprite.texture.width,r.y/sprite.texture.height,r.width/sprite.texture.width,r.height/sprite.texture.height),true);
        }
        GUI.color=Color.white;
    }
    static readonly Dictionary<string,Texture2D> atlasCache=new Dictionary<string,Texture2D>();
    public static void ReleaseCompositeCache(){foreach(var a in atlasCache.Values)Object.DestroyImmediate(a);atlasCache.Clear();}
    public static Texture2D Composite(FishVisualCatalog catalog,FishVisualCatalog.Frame frame,FishVisualGenes genes)
    {
        int w=(int)frame.source.rect.width,h=(int)frame.source.rect.height;var pixels=new Color[w*h];
        for(int layer=0;layer<7;layer++)
        {
            if(layer==4&&genes.pattern==FishPattern.Plain||layer==6&&genes.effect==FishEffect.None)continue;
            var sprite=frame.fullOverride!=null?(layer==0?frame.fullOverride:null):catalog.LayerSprite(frame,layer,genes);if(sprite==null)continue;
            string path=AssetDatabase.GetAssetPath(sprite);if(!atlasCache.TryGetValue(path,out var atlas)){atlas=new Texture2D(2,2,TextureFormat.RGBA32,false);atlas.LoadImage(File.ReadAllBytes(path));atlasCache.Add(path,atlas);}
            var rect=sprite.rect;var src=atlas.GetPixels((int)rect.x,(int)rect.y,(int)rect.width,(int)rect.height);Color tint=frame.fullOverride!=null?Color.white:catalog.content.ColorFor(genes,layer);
            var offset=frame.source.pivot-sprite.pivot;int ox=Mathf.RoundToInt(offset.x),oy=Mathf.RoundToInt(offset.y);
            for(int k=0;k<src.Length;k++)
            {
                int j=(oy+k/(int)rect.width)*w+ox+k%(int)rect.width;
                Color s=src[k]*tint,d=pixels[j];float a=s.a+d.a*(1-s.a);
                if(a>0)pixels[j]=new Color((s.r*s.a+d.r*d.a*(1-s.a))/a,(s.g*s.a+d.g*d.a*(1-s.a))/a,(s.b*s.a+d.b*d.a*(1-s.a))/a,a);
            }
        }
        var result=new Texture2D(w,h,TextureFormat.RGBA32,false);result.SetPixels(pixels);result.Apply();return result;
    }
    public static bool Aligned(Sprite sprite,Sprite source)
    {
        if(sprite==null)return true;
        var offset=source.pivot-sprite.pivot;
        return sprite.pixelsPerUnit==source.pixelsPerUnit&&offset.x>=-0.01f&&offset.y>=-0.01f&&offset.x+sprite.rect.width<=source.rect.width+0.01f&&offset.y+sprite.rect.height<=source.rect.height+0.01f&&Mathf.Abs(offset.x-Mathf.Round(offset.x))<0.01f&&Mathf.Abs(offset.y-Mathf.Round(offset.y))<0.01f;
    }
    public static string Export()
    {
        string root="TrainingRuns/Phase12C";Directory.CreateDirectory(root+"/previews");
        var content=OffspringContentBuilder.Content;var catalog=OffspringContentBuilder.Catalog;int checks=0,previews=0;var report=new List<object>();
        var saved=PlayerPrefs.GetString("pf_tank_v1","");var rng=JsonUtility.ToJson(UnityEngine.Random.state);
        var html=new StringBuilder("<!doctype html><html><meta charset='utf-8'><title>FINPALS offspring gallery</title><style>body{background:#101a2e;color:#ede9df;font:15px system-ui;margin:28px}h1{color:#a9dddd}section{display:grid;grid-template-columns:repeat(auto-fill,minmax(175px,1fr));gap:12px}figure{margin:0;padding:16px;background:#19253b;border:1px solid #34415c;border-radius:12px;text-align:center}img{image-rendering:pixelated;object-fit:contain;width:145px;height:125px}small{display:block;color:#cfbcf0}p{max-width:850px;line-height:1.5}</style><h1>FINPALS • Offspring collection</h1><p>Eight curated standard recipes across 11 species, plus Moonveil and Sunflare. Weights below are content targets only; the breeding system is unchanged. Common 70% · Uncommon 22% · Rare 6.5% · Ultra-Rare 1.4% · Special 0.1%.</p>");
        try
        {
            if(content.rarityWeights.Sum(t=>t.weight)!=10000)throw new Exception("Rarity weights must total 10000");checks++;
            for(int b=0;b<16;b++)for(int a=0;a<16;a++)
            {
                int mapped=content.Compatible(b,a);if(!content.palettes[b].compatibleAccents.Contains(mapped))throw new Exception("Unsafe accent");checks++;
            }
            var registry=SpeciesRegistry.Get();foreach(var species in registry.common.Concat(registry.rare).Where(s=>s!=null))
            {
                html.Append("<h2>"+species.displayName+"</h2><section>");
                var recipes=content.recipes.Where(r=>string.IsNullOrEmpty(r.specialSpecies)||species.id=="goldfish").ToArray();
                var frames=OffspringContentBuilder.Frames(species.GetComponent<SwimAnimation>());
                foreach(var recipe in recipes)
                {
                    var genome=recipe.Genome(species.id);var genes=genome.Visual;
                    foreach(var source in frames)
                    {
                        var frame=catalog.Find(genes,source);if(frame==null)throw new Exception("Missing content frame "+species.id+" / "+source.name);
                        if(!string.IsNullOrEmpty(recipe.specialSpecies)&&frame.fullOverride==null)throw new Exception("Missing special frame");
                        for(int i=0;i<7;i++)
                        {
                            var sprite=frame.fullOverride??catalog.LayerSprite(frame,i,genes);if(sprite==null)continue;
                            if(!Aligned(sprite,source))throw new Exception("Misaligned layer");checks++;
                        }
                        checks++;
                    }
                    var first=species.GetComponent<SwimAnimation>().swimFrames[0];var selected=catalog.Find(genes,first);var image=Composite(catalog,selected,genes);
                    var encoded=image.EncodeToPNG();string name=species.id+"-"+recipe.name.Replace(' ','-');File.WriteAllBytes(root+"/previews/"+name+".png",encoded);
                    var loaded=JsonUtility.FromJson<FishGenome>(JsonUtility.ToJson(genome));var second=Composite(catalog,catalog.Find(loaded.Visual,first),loaded.Visual);
                    if(!encoded.SequenceEqual(second.EncodeToPNG()))throw new Exception("Saved appearance drift");checks++;Object.DestroyImmediate(image);Object.DestroyImmediate(second);
                    html.Append("<figure><img src='data:image/png;base64,"+Convert.ToBase64String(encoded)+"'><figcaption>"+recipe.name+"<small>"+recipe.tier+"</small></figcaption></figure>");previews++;
                }
                report.Add(new{species=species.id,frames=frames.Count,recipes=recipes.Length});html.Append("</section>");
            }
            html.Append("<p>Compatibility preserves the saved body color and deterministically harmonizes secondary/fin accents. It does not rewrite genes or change rarity. Special IDs follow the original Phase 12A recipes. Production prefabs have not been switched to this catalog.</p></html>");
            File.WriteAllText(root+"/gallery.html",html.ToString());
            if(saved!=PlayerPrefs.GetString("pf_tank_v1","")||rng!=JsonUtility.ToJson(UnityEngine.Random.state))throw new Exception("Save/RNG changed");
            int frozen=FinpalsBrainReleaseLock.Verify(true);
            var result=JsonConvert.SerializeObject(new{status="PASS",checks,previews,species=report,frozenFiles=frozen,saveRngPreserved=true,atlasBytes=Directory.GetFiles(OffspringContentBuilder.Root,"*.png").Sum(p=>new FileInfo(p).Length)},Formatting.Indented);
            File.WriteAllText(root+"/verification.json",result);return result;
        }
        finally{foreach(var a in atlasCache.Values)Object.DestroyImmediate(a);atlasCache.Clear();}
    }
}
