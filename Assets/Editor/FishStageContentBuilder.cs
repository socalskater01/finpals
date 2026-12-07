using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEditor;
using Object=UnityEngine.Object;

// Offline native-pixel stage content. Runtime only selects authored sprites; it never resizes textures.
public static class FishStageContentBuilder
{
    const string Root="Assets/Art/Offspring12D";
    sealed class Tile {public string name;public Texture2D tex;public Sprite source;public Vector2 pivot;}
    static readonly Dictionary<string,Texture2D> textures=new Dictionary<string,Texture2D>();
    [MenuItem("Tools/FINPALS/Genetics/Build life-stage art and preview")]
    public static void Build()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Use Edit mode");
        // the atlases are rewritten in place: release loaded copies first, or Windows refuses the
        // write (IO error 1224, file is memory-mapped) and metas can come out half-written
        EditorUtility.UnloadUnusedAssetsImmediate();System.GC.Collect();
        Directory.CreateDirectory(Root);Directory.CreateDirectory("TrainingRuns/Phase12D");
        try
        {
            var adult=OffspringContentBuilder.Catalog;
            var stages=new FishVisualCatalog[2];
            for(int stage=0;stage<2;stage++)
            {
                string stageName=stage==0?"Fry":"Juvenile";var entries=new List<FishVisualCatalog.Frame>();
                foreach(var species in adult.frames.GroupBy(f=>f.baseSpecies))
                {
                    File.WriteAllText("TrainingRuns/Phase12D/progress.txt",stageName+" "+species.Key);
                    var tiles=new List<Tile>();var pixelCache=new Dictionary<string,string>();var cache=new Dictionary<string,string>();var pending=new List<Action<Dictionary<string,Sprite>>>();
                    foreach(var original in species)
                    {
                        var f=new FishVisualCatalog.Frame{baseSpecies=original.baseSpecies,specialSpecies=original.specialSpecies,source=original.source,pattern=original.pattern,eye=original.eye,effect=original.effect,bodyPalette=original.bodyPalette,secondaryPalette=original.secondaryPalette,finPalette=original.finPalette};
                        Func<Sprite,int,string> add=(sprite,layer)=>
                        {
                            if(sprite==null)return null;
                            string key=sprite.GetInstanceID()+":"+layer+":"+original.source.pivot;
                            if(cache.TryGetValue(key,out var found))return found;
                            var rendered=Redraw(sprite,original.source,stage,layer);PixelGridSnap.Snap(rendered,Mathf.Max(1,Mathf.RoundToInt(original.source.pixelsPerUnit/32f)));var px=rendered.GetPixels32();int x0=rendered.width,y0=rendered.height,x1=-1,y1=-1;
                            for(int y=0;y<rendered.height;y++)for(int x=0;x<rendered.width;x++)if(px[y*rendered.width+x].a>0){x0=Math.Min(x0,x);y0=Math.Min(y0,y);x1=Math.Max(x1,x);y1=Math.Max(y1,y);}
                            if(x1<0){Object.DestroyImmediate(rendered);cache.Add(key,null);return null;}
                            var cropped=new Texture2D(x1-x0+1,y1-y0+1,TextureFormat.RGBA32,false);cropped.SetPixels(rendered.GetPixels(x0,y0,cropped.width,cropped.height));cropped.Apply();Object.DestroyImmediate(rendered);
                            var pivot=original.source.pivot-new Vector2(x0,y0);string hash;
                            using(var sha=System.Security.Cryptography.SHA256.Create())hash=Convert.ToBase64String(sha.ComputeHash(cropped.GetRawTextureData()))+cropped.width+":"+cropped.height+":"+pivot;
                            if(pixelCache.TryGetValue(hash,out var reused)){cache.Add(key,reused);Object.DestroyImmediate(cropped);return reused;}
                            string name="stage_"+tiles.Count;cache.Add(key,name);pixelCache.Add(hash,name);
                            tiles.Add(new Tile{name=name,source=original.source,tex=cropped,pivot=pivot});return name;
                        };
                        if(original.fullOverride!=null){string id=add(original.fullOverride,7);pending.Add(map=>f.fullOverride=map[id]);}
                        else
                        {
                            string[] a=original.layers.Select((s,i)=>add(s,i)).ToArray();
                            string[] p=original.patternVariants.Select(s=>add(s,4)).ToArray(),e=original.eyeVariants.Select(s=>add(s,5)).ToArray(),g=original.effectVariants.Select(s=>add(s,6)).ToArray();
                            pending.Add(map=>{f.layers=a.Select(k=>k==null?null:map[k]).ToArray();f.patternVariants=p.Select(k=>k==null?null:map[k]).ToArray();f.eyeVariants=e.Select(k=>k==null?null:map[k]).ToArray();f.effectVariants=g.Select(k=>k==null?null:map[k]).ToArray();});
                        }
                        entries.Add(f);
                    }
                    var atlas=new Texture2D(2,2,TextureFormat.RGBA32,false);var rects=atlas.PackTextures(tiles.Select(t=>t.tex).ToArray(),2,4096,false);var meta=new SpriteMetaData[tiles.Count];
                    for(int i=0;i<tiles.Count;i++)
                    {
                        var t=tiles[i];var r=rects[i];int w=Mathf.RoundToInt(r.width*atlas.width),h=Mathf.RoundToInt(r.height*atlas.height);
                        if(w!=t.tex.width||h!=t.tex.height)throw new Exception("Stage atlas downsample");
                        meta[i]=new SpriteMetaData{name=t.name,alignment=(int)SpriteAlignment.Custom,pivot=new Vector2(t.pivot.x/w,t.pivot.y/h),rect=new Rect(Mathf.RoundToInt(r.x*atlas.width),Mathf.RoundToInt(r.y*atlas.height),w,h)};
                    }
                    string path=Root+"/"+species.Key+"-"+stageName+".png";File.WriteAllBytes(path,atlas.EncodeToPNG());Object.DestroyImmediate(atlas);
                    AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                    importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Multiple;importer.spritePixelsPerUnit=tiles[0].source.pixelsPerUnit;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=4096;
                    var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);settings.spriteMeshType=SpriteMeshType.FullRect;importer.SetTextureSettings(settings);
                    #pragma warning disable 618
                    importer.spritesheet=meta;
                    #pragma warning restore 618
                    importer.SaveAndReimport();var sprites=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s=>s.name);
                    foreach(var apply in pending)apply(sprites);foreach(var tile in tiles)Object.DestroyImmediate(tile.tex);
                }
                string catalogPath=Root+"/"+stageName+".asset";var catalog=AssetDatabase.LoadAssetAtPath<FishVisualCatalog>(catalogPath);
                if(catalog==null){catalog=ScriptableObject.CreateInstance<FishVisualCatalog>();AssetDatabase.CreateAsset(catalog,catalogPath);}
                foreach(var f in entries)f.RecordIntegrity();
                catalog.frames=entries.ToArray();catalog.content=adult.content;EditorUtility.SetDirty(catalog);stages[stage]=catalog;
                foreach(var group in entries.GroupBy(f=>f.baseSpecies))
                {
                    string path=Root+"/"+group.Key+"-"+stageName+".asset";var c=AssetDatabase.LoadAssetAtPath<FishVisualCatalog>(path);
                    if(c==null){c=ScriptableObject.CreateInstance<FishVisualCatalog>();AssetDatabase.CreateAsset(c,path);}
                    c.frames=group.ToArray();c.content=adult.content;EditorUtility.SetDirty(c);
                    var parent=AssetDatabase.LoadAssetAtPath<FishVisualCatalog>(OffspringContentBuilder.Root+"/Catalogs/"+group.Key+".asset");
                    if(stage==0)parent.fry=c;else parent.juvenile=c;EditorUtility.SetDirty(parent);
                }
            }
            adult.fry=stages[0];adult.juvenile=stages[1];EditorUtility.SetDirty(adult);AssetDatabase.SaveAssets();Export();File.WriteAllText("TrainingRuns/Phase12D/progress.txt","Complete");
        }
        finally{foreach(var t in textures.Values)Object.DestroyImmediate(t);textures.Clear();}
    }
    static Texture2D Redraw(Sprite sprite,Sprite source,int stage,int layer)
    {
        string path=AssetDatabase.GetAssetPath(sprite);if(!textures.TryGetValue(path,out var atlas)){atlas=new Texture2D(2,2);atlas.LoadImage(File.ReadAllBytes(path));textures.Add(path,atlas);}
        int w=(int)source.rect.width,h=(int)source.rect.height;var pixels=new Color[w*h];var r=sprite.rect;var src=atlas.GetPixels((int)r.x,(int)r.y,(int)r.width,(int)r.height);var offset=source.pivot-sprite.pivot;
        // Authored proportions: short, round fry; intermediate juvenile. Pixels remain native-sized.
        float sx=stage==0?.58f:.80f,sy=stage==0?.72f:.88f;
        Vector2 pivot=source.pivot;
        if(layer==5)
        {
            // Reposition the original eye cluster intact instead of shrinking away its pupil/highlight.
            Vector2 center=offset+new Vector2(r.width/2,r.height/2);Vector2 target=pivot+Vector2.Scale(center-pivot,new Vector2(sx,sy));
            int ox=Mathf.RoundToInt(target.x-r.width/2),oy=Mathf.RoundToInt(target.y-r.height/2);
            for(int y=0;y<(int)r.height;y++)for(int x=0;x<(int)r.width;x++)if(ox+x>=0&&ox+x<w&&oy+y>=0&&oy+y<h)pixels[(oy+y)*w+ox+x]=src[y*(int)r.width+x];
        }
        else for(int y=0;y<h;y++)for(int x=0;x<w;x++)
        {
            int px=Mathf.RoundToInt((x-pivot.x)/sx+pivot.x-offset.x),py=Mathf.RoundToInt((y-pivot.y)/sy+pivot.y-offset.y);
            if(px<0||py<0||px>=r.width||py>=r.height)continue;Color c=src[py*(int)r.width+px];
            // Less visible ornament, same inherited allele and palette. Detail emerges with age.
            if(layer==4)c.a*=stage==0?.40f:.75f;if(layer==6)c.a*=stage==0?.45f:.75f;
            pixels[y*w+x]=c;
        }
        if(layer==7)
        {
            // Special full-frame art needs the same minimum pupil guarantee as modular eyes.
            for(int y=0;y<(int)r.height;y++)for(int x=0;x<(int)r.width;x++)
            {
                var c=src[y*(int)r.width+x];if(c.a<.5f||c.r>.15f||c.g>.13f||c.b>.13f||x<r.width*.60f||y<r.height*.40f)continue;
                int tx=Mathf.RoundToInt(pivot.x+(x+offset.x-pivot.x)*sx),ty=Mathf.RoundToInt(pivot.y+(y+offset.y-pivot.y)*sy);
                if(tx>=0&&tx<w&&ty>=0&&ty<h)pixels[ty*w+tx]=c;
            }
        }
        var result=new Texture2D(w,h,TextureFormat.RGBA32,false);result.SetPixels(pixels);result.Apply();return result;
    }
    public static string Export()
    {
        string root="TrainingRuns/Phase12D";Directory.CreateDirectory(root+"/previews");var adult=OffspringContentBuilder.Catalog;int checks=0,previews=0;
        var html=new StringBuilder("<html><meta charset='utf-8'><title>FINPALS life stages</title><style>body{background:#101a2e;color:#eee;font:16px system-ui;margin:30px}.row{display:flex;gap:12px}figure{margin:0;background:#19253b;padding:16px}img{width:160px;height:130px;object-fit:contain;image-rendering:pixelated}</style><h1>Same genes, three life stages</h1><p>Fry → Juvenile → Adult. Existing elapsed active-tank growth and saves remain authoritative. Elder uses Adult art.</p>");
        try
        {
        foreach(var species in SpeciesRegistry.Get().common.Concat(SpeciesRegistry.Get().rare).Where(s=>s!=null))
        foreach(var recipe in adult.content.recipes.Where(r=>string.IsNullOrEmpty(r.specialSpecies)||species.id=="goldfish"))
        {
            var genome=recipe.Genome(species.id);string genes=JsonUtility.ToJson(genome);html.Append("<h3>"+species.displayName+" · "+recipe.name+" · "+recipe.tier+"</h3><div class=row>");
            for(int stage=0;stage<3;stage++)
            {
                previews++;var catalog=adult.ForStage(stage);foreach(var source in OffspringContentBuilder.Frames(species.GetComponent<SwimAnimation>())){var f=catalog.Find(genome.Visual,source);if(f==null)throw new Exception("Missing stage frame");checks++;}
                var first=species.GetComponent<SwimAnimation>().swimFrames[0];var frame=catalog.Find(genome.Visual,first);var t=OffspringContentGallery.Composite(catalog,frame,genome.Visual);byte[] png=t.EncodeToPNG();Object.DestroyImmediate(t);
                var restored=JsonUtility.FromJson<FishGenome>(genes);var again=OffspringContentGallery.Composite(catalog,frame,restored.Visual);if(!png.SequenceEqual(again.EncodeToPNG()))throw new Exception("Appearance changed after gene load");Object.DestroyImmediate(again);checks++;
                string name=species.id+"-"+recipe.name.Replace(' ','-')+"-"+stage+".png";File.WriteAllBytes(root+"/previews/"+name,png);
                html.Append("<figure><img src='data:image/png;base64,"+Convert.ToBase64String(png)+"'><figcaption>"+new[]{"Fry","Juvenile","Adult"}[stage]+"</figcaption></figure>");
            }
            if(genes!=JsonUtility.ToJson(genome))throw new Exception("Genes mutated");checks++;html.Append("</div>");
        }
        File.WriteAllText(root+"/gallery.html",html.ToString()+"</html>");var report=Newtonsoft.Json.JsonConvert.SerializeObject(new{status="PASS",checks,previews,frozenHashes=FinpalsBrainReleaseLock.Verify(true)});File.WriteAllText(root+"/verification.json",report);return report;
        }
        finally{OffspringContentGallery.ReleaseCompositeCache();}
    }
}
