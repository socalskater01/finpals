using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using Newtonsoft.Json;
using Object=UnityEngine.Object;

// Deterministic content compiler. Writes only the dedicated Offspring12C asset folder.
// Source art and source sprite importers are read-only. No gameplay RNG or save access.
public static class OffspringContentBuilder
{
    public const string Root="Assets/Art/Offspring12C";
    public static OffspringVisualContent Content=>AssetDatabase.LoadAssetAtPath<OffspringVisualContent>(Root+"/Content.asset");
    public static FishVisualCatalog Catalog=>AssetDatabase.LoadAssetAtPath<FishVisualCatalog>(Root+"/Catalog.asset");
    sealed class Tile {public Texture2D texture;public string key;public Sprite source;public Vector2 pivot;}
    sealed class Pending {public FishVisualCatalog.Frame frame;public string[] basic,patterns,eyes,effects;public string special;}
    static readonly Dictionary<string,string> tileCache=new Dictionary<string,string>();
    static Color Hex(string value){ColorUtility.TryParseHtmlString("#"+value,out var c);return c;}
    static OffspringVisualContent.Recipe Recipe(string name,string tier,int b,int s,int f,int p,int e,int fx,string special=null)=>new OffspringVisualContent.Recipe{name=name,tier=tier,body=b,secondary=s,fin=f,pattern=p,eye=e,effect=fx,specialSpecies=special};
    [MenuItem("Tools/FINPALS/Genetics/Build curated offspring content")]
    static void Menu(){Build();}
    public static string Build(string onlySpecies=null)
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Build content in Edit mode");
        // the atlases are rewritten in place: release loaded copies first, or Windows refuses the
        // write (IO error 1224, file is memory-mapped) and metas can come out half-written
        EditorUtility.UnloadUnusedAssetsImmediate();System.GC.Collect();
        Directory.CreateDirectory(Root);Directory.CreateDirectory("TrainingRuns/Phase12C");
        var content=Content??ScriptableObject.CreateInstance<OffspringVisualContent>();
        string[] names={"Amber","Coral","Rose","Orchid","Violet","Indigo","Ocean","Azure","Ice","Teal","Jade","Lime","Gold","Pearl","Midnight","Opal"};
        string[] colors={"F4A449","F17F70","E989B8","B967AD","9C8ADD","6779B8","609AD0","79BDE0","A2DADA","61B6AA","85B980","BEC979","F3CF79","F4EBDA","444E72","CBDAD9"};
        int[][] pairs={new[]{12,13,1,14},new[]{13,0,2,14},new[]{13,4,3,15},new[]{13,2,4,15},new[]{13,8,15,5},new[]{13,8,14,4},new[]{13,8,9,15},new[]{13,6,8,15},new[]{14,5,6,13},new[]{13,8,6,10},new[]{13,12,9,14},new[]{13,10,9,14},new[]{14,0,13,1},new[]{4,6,9,12},new[]{13,15,5,8},new[]{4,8,13,14}};
        content.palettes=Enumerable.Range(0,16).Select(i=>new OffspringVisualContent.Swatch{name=names[i],color=Hex(colors[i]),compatibleAccents=pairs[i]}).ToArray();
        content.rarityWeights=new[]{new OffspringVisualContent.Tier{name="Common",weight=7000},new OffspringVisualContent.Tier{name="Uncommon",weight=2200},new OffspringVisualContent.Tier{name="Rare",weight=650},new OffspringVisualContent.Tier{name="Ultra-Rare",weight=140},new OffspringVisualContent.Tier{name="Special",weight=10}};
        content.recipes=new[]{Recipe("Amber Cream","Common",0,13,1,0,0,0),Recipe("Coral Bloom","Uncommon",1,13,2,1,0,0),Recipe("Lagoon Stripe","Uncommon",9,8,6,3,0,0),Recipe("Midnight Lace","Rare",14,15,5,4,1,0),Recipe("Rose Quartz","Rare",2,13,4,5,2,1),Recipe("Jade Mosaic","Rare",10,12,9,6,0,0),Recipe("Astral Opal","Ultra-Rare",15,4,8,7,3,3),Recipe("Ember Prism","Ultra-Rare",0,12,1,4,2,2),Recipe("Moonveil","Special",5,13,8,3,2,1,"goldfish_moonveil"),Recipe("Sunflare","Special",0,12,1,4,2,1,"goldfish_sunflare")};
        content.recipes=content.recipes.Concat(OffspringExpansionContent.Recipes()).ToArray();
        if(Content==null)AssetDatabase.CreateAsset(content,Root+"/Content.asset");EditorUtility.SetDirty(content);
        var catalog=Catalog??ScriptableObject.CreateInstance<FishVisualCatalog>();var frames=onlySpecies==null?new List<FishVisualCatalog.Frame>():catalog.frames.Where(f=>f.baseSpecies!=onlySpecies).ToList();int tilesTotal=0;
        var reg=SpeciesRegistry.Get();var speciesAssets=reg.common.Concat(reg.rare).Where(s=>s!=null).ToArray();
        foreach(var speciesAsset in speciesAssets)
        {
            if(onlySpecies!=null&&speciesAsset.id!=onlySpecies)continue;
            tileCache.Clear();
            File.WriteAllText("TrainingRuns/Phase12C/progress.txt","Building "+speciesAsset.id);
            var tiles=new List<Tile>();var pending=new List<Pending>();string species=speciesAsset.id;
            foreach(var sprite in Frames(speciesAsset.GetComponent<SwimAnimation>()))
            {
                string key=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(sprite));
                // HD: K = fine pixels per art pixel (128 PPU art = 4); the outline is EW px deep
                K=Mathf.Max(1,Mathf.RoundToInt(sprite.pixelsPerUnit/32f));EW=K>=4?(species=="seahorse"||species=="pygmy"||species=="seadragon"?4:2):1;   // seahorses: bold 2-pixel outline
                var source=Read(sprite);int w=source.width,h=source.height;var pixels=source.GetPixels32();
                var bounds=Bounds(pixels,w,h);var body=new bool[pixels.Length];var eye=new bool[pixels.Length];
                bool upright=species=="seahorse"||species=="pygmy"||species=="seadragon";
                for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                {
                    int j=y*w+x;float u=(x-bounds.xMin)/Mathf.Max(1f,bounds.width-1),v=(y-bounds.yMin)/Mathf.Max(1f,bounds.height-1);
                    var c=pixels[j];float cx=.60f,cy=.5f,rx=.37f,ry=.33f;
                    if(species=="betta"){cx=.69f;rx=.26f;ry=.24f;}if(species=="angelfish"){cx=.64f;rx=.26f;ry=.29f;}
                    if(species=="discus"||species=="pufferfish"){rx=.39f;ry=.43f;}if(species=="lionfish"){rx=.30f;ry=.27f;}
                    if(upright){cx=.50f;cy=.44f;rx=.25f;ry=.31f;}
                    body[j]=c.a>0&&Mathf.Pow((u-cx)/rx,2)+Mathf.Pow((v-cy)/ry,2)<1;
                    bool pupil=Math.Abs(c.r-22)+Math.Abs(c.g-12)+Math.Abs(c.b-10)<32;
                    eye[j]=c.a>0&&pupil&&(upright?u>.38f&&v>.66f:u>.69f&&v>.48f);
                }
                if(sprite.pixelsPerUnit>=63f)
                {
                    // HD (64 PPU) art: its pupils are bigger, so the whole pupil is grown from the part found
                    // above (rows below the 48% line were being dropped), and the painted catch-light pixel
                    // inside the pupil counts as eye too, so the eye layer can draw its own glint there.
                    bool grew=true;
                    while(grew)
                    {
                        grew=false;
                        for(int y=1;y<h-1;y++)for(int x=1;x<w-1;x++)
                        {
                            int j=y*w+x;if(eye[j]||pixels[j].a==0)continue;var c=pixels[j];
                            bool pupil=Math.Abs(c.r-22)+Math.Abs(c.g-12)+Math.Abs(c.b-10)<32;
                            int n=(eye[j-1]?1:0)+(eye[j+1]?1:0)+(eye[j-w]?1:0)+(eye[j+w]?1:0);
                            if(pupil&&n>0||c.r>235&&c.g>235&&c.b>220&&n>=3){eye[j]=true;grew=true;}
                        }
                    }
                }
                // Source-neutral layers retain original silhouette, shading, native dark outline and eye readability.
                var p=new Pending{frame=new FishVisualCatalog.Frame{baseSpecies=species,source=sprite},basic=new string[7],patterns=new string[8],eyes=new string[4],effects=new string[4]};
                // Tone map (ModularFish gradient-maps it through the gene colours): crisp dark outline,
                // the source's own markings, rounded 2.5D body volume, rim light and glints.
                var tone=Tones(pixels,w,h,bounds,body,eye,species);
                for(int layer=0;layer<4;layer++)p.basic[layer]=Add(tiles,key+"_l"+layer,sprite,Paint(pixels,w,h,(x,y,j)=>
                {
                    bool outline=Edge(pixels,w,h,x,y);bool core=body[j]&&!outline&&!eye[j];float v=(y-bounds.yMin)/Mathf.Max(1f,bounds.height-1);
                    bool take=layer==0?outline||eye[j]:layer==1?core:layer==2?core&&v<.43f:!body[j]&&!outline&&!eye[j];
                    if(!take)return Color.clear;
                    float t=tone[j];
                    return new Color(t,t,t,pixels[j].a/255f);
                }));
                for(int variant=1;variant<8;variant++)
                {
                    int k=variant;
                    p.patterns[k]=Add(tiles,key+"_p"+k,sprite,Paint(pixels,w,h,(x,y,j)=>
                    {
                        if(!body[j]||eye[j]||Edge(pixels,w,h,x,y))return Color.clear;
                        float u=(x-bounds.xMin)/Mathf.Max(1f,bounds.width-1),v=(y-bounds.yMin)/Mathf.Max(1f,bounds.height-1);
                        if(u>.77f||v<.30f||v>.73f)return Color.clear;
                        // art units: fa/fb are continuous (smooth edges on the fine grid), ia/ib whole art pixels
                        float fa=(x-bounds.xMin)/(float)K,fb=(y-bounds.yMin)/(float)K;int a=(x-bounds.xMin)/K,b=(y-bounds.yMin)/K;bool hit=false;
                        // Bold, clean pixel shapes (no thin hatching); each mark takes the body's own
                        // light so it wraps around the fish instead of sitting flat on top.
                        switch(k)
                        {
                            case 1:hit=Mathf.Repeat(fa+fb/3f,6f)<2f;break;                                         // stripes: slanted 2px
                            case 2:{float cx=Mathf.Repeat(fa+(Mathf.Floor(fb/5f)%2)*3f,6f)-2f,cy=Mathf.Repeat(fb,5f)-2f;hit=K>1?cx*cx+cy*cy<=1.15f:cx>=-1&&cx<1&&cy>=-1&&cy<1;break;} // spots: staggered round
                            case 3:hit=Mathf.Repeat(fa,10f)<3f;break;                                              // bands: bold 3px
                            case 4:hit=Mathf.Sin(fa*.55f+Mathf.Sin(fb*.8f)*1.6f)+Mathf.Sin(fb*.45f-fa*.2f)>1.05f;break; // marble: flowing blobs
                            case 5:hit=(a*7+b*13)%19==0||(a*5+b*11)%23==0;break;                                  // speckle
                            case 6:hit=((a/4+b/3)%2==0)&&a%4!=0&&b%3!=0;break;                                    // mosaic tiles
                            case 7:hit=(a*11+b*7)%31==0;break;                                                    // constellation
                        }
                        if(!hit)return Color.clear;
                        float t=k==7?1f:Mathf.Max(.45f,tone[j]);
                        return new Color(t,t,t,1f);
                    }));
                }
                for(int k=0;k<4;k++)
                {
                    int variant=k;
                    p.eyes[k]=Add(tiles,key+"_e"+k,sprite,Paint(pixels,w,h,(x,y,j)=>
                    {
                        if(eye[j])
                        {
                            // Keep tiny pupils dark; only larger clusters receive a single upper-left glint.
                            bool glint=K>1?pixels[j].r>235&&pixels[j].g>235:x>0&&y>0&&y<h-1&&!eye[j+w]&&!eye[j-1]&&eye[j+1]&&eye[j-w];
                            return glint?new Color(.98f,.97f,.91f):new Color(.065f,.055f,.085f);
                        }
                        int rr=K>1?K/2+1:1;bool near=false;for(int dy=-rr;dy<=rr;dy++)for(int dx=-rr;dx<=rr;dx++){int xx=x+dx,yy=y+dy;if(dx*dx+dy*dy<=rr*rr+1&&xx>=0&&xx<w&&yy>=0&&yy<h&&eye[yy*w+xx])near=true;}
                        if(!near||pixels[j].a==0)return Color.clear;
                        return variant==0?new Color(.92f,.89f,.78f):variant==1?new Color(.96f,.92f,.80f):variant==2?new Color(.75f,1,1):new Color(1,.87f,.54f);
                    }));
                }
                for(int k=1;k<4;k++)
                {
                    int variant=k;
                    p.effects[k]=Add(tiles,key+"_g"+k,sprite,Paint(pixels,w,h,(x,y,j)=>
                    {
                        if(pixels[j].a==0||eye[j])return Color.clear;
                        bool edge=Edge(pixels,w,h,x,y);float v=(y-bounds.yMin)/Mathf.Max(1f,bounds.height-1);
                        // glow sits just inside the outline so the outline itself stays crisp and dark
                        bool inner=!edge&&Near(pixels,w,h,x,y,K>1?2:1);
                        int gx=K>1?x/2:x,gy=K>1?y/2:y;   // sparkles: 2px dots at HD
                        bool hit=variant==1?inner&&v>.66f:variant==2?inner&&(gx+gy)%3!=0:body[j]&&(gx*13+gy*19)%53==0;
                        return hit?new Color(1,1,1,variant==1?.32f:variant==2?.55f:.95f):Color.clear;
                    }));
                }
                pending.Add(p);
                if(species=="goldfish")foreach(string special in new[]{"moonveil","sunflare"})
                {
                    var specialFrame=new Pending{frame=new FishVisualCatalog.Frame{baseSpecies=species,specialSpecies="goldfish_"+special,source=sprite}};
                    specialFrame.special=Add(tiles,key+"_"+special,sprite,Special(pixels,w,h,bounds,body,eye,special));pending.Add(specialFrame);
                }
                // Additional looks are selected entirely from existing inherited alleles.
                foreach(var recipe in OffspringExpansionContent.Recipes())
                {
                    if(!string.IsNullOrEmpty(recipe.specialSpecies)&&species!="goldfish")continue;
                    var f=new FishVisualCatalog.Frame{baseSpecies=species,source=sprite,specialSpecies=recipe.specialSpecies,
                        bodyPalette=recipe.body,secondaryPalette=recipe.secondary,finPalette=recipe.fin,pattern=recipe.pattern,eye=recipe.eye,effect=recipe.effect};
                    var extra=new Pending{frame=f};
                    if(!string.IsNullOrEmpty(recipe.specialSpecies))
                        extra.special=Add(tiles,key+"_expanded_"+recipe.name,sprite,OffspringExpansionContent.Paint(pixels,w,h,bounds,body,eye,recipe,-1));
                    else
                    {
                        extra.basic=(string[])p.basic.Clone();extra.patterns=(string[])p.patterns.Clone();extra.eyes=(string[])p.eyes.Clone();extra.effects=(string[])p.effects.Clone();
                        extra.basic[0]=Add(tiles,key+"_outline_"+recipe.name,sprite,OffspringExpansionContent.Paint(pixels,w,h,bounds,body,eye,recipe,0));
                        extra.basic[3]=Add(tiles,key+"_fin_"+recipe.name,sprite,OffspringExpansionContent.Paint(pixels,w,h,bounds,body,eye,recipe,3));
                        extra.patterns[recipe.pattern]=Add(tiles,key+"_mark_"+recipe.name,sprite,OffspringExpansionContent.Paint(pixels,w,h,bounds,body,eye,recipe,4));
                        extra.eyes[recipe.eye]=Add(tiles,key+"_eye_"+recipe.name,sprite,OffspringExpansionContent.Paint(pixels,w,h,bounds,body,eye,recipe,5));
                        extra.effects[recipe.effect]=Add(tiles,key+"_glow_"+recipe.name,sprite,OffspringExpansionContent.Paint(pixels,w,h,bounds,body,eye,recipe,6));
                    }
                    pending.Add(extra);
                }
                Object.DestroyImmediate(source);
            }
            var sprites=Atlas(species,tiles);tilesTotal+=tiles.Count;
            foreach(var p in pending)
            {
                if(p.special!=null)p.frame.fullOverride=sprites[p.special];
                else {p.frame.layers=Resolve(p.basic,sprites);p.frame.patternVariants=Resolve(p.patterns,sprites);p.frame.eyeVariants=Resolve(p.eyes,sprites);p.frame.effectVariants=Resolve(p.effects,sprites);}
                frames.Add(p.frame);
            }
            foreach(var tile in tiles)Object.DestroyImmediate(tile.texture);
        }
        foreach(var f in frames)f.RecordIntegrity();
        catalog.content=content;catalog.frames=frames.ToArray();if(Catalog==null)AssetDatabase.CreateAsset(catalog,Root+"/Catalog.asset");EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssets();
        BuildSpeciesCatalogs();
        string report=JsonConvert.SerializeObject(new{status="BUILT",species=speciesAssets.Length,buildScope=onlySpecies??"all",catalogFrames=frames.Count,sprites=tilesTotal,rarityWeightsContentOnly=true},Formatting.Indented);File.WriteAllText("TrainingRuns/Phase12C/build.json",report);File.WriteAllText("TrainingRuns/Phase12C/progress.txt","Complete");return report;
    }
    public static void BuildSpeciesCatalogs()
    {
        if(!AssetDatabase.IsValidFolder(Root+"/Catalogs"))AssetDatabase.CreateFolder(Root,"Catalogs");
        foreach(var group in Catalog.frames.GroupBy(f=>f.baseSpecies))
        {
            string path=Root+"/Catalogs/"+group.Key+".asset";var c=AssetDatabase.LoadAssetAtPath<FishVisualCatalog>(path);
            if(c==null){c=ScriptableObject.CreateInstance<FishVisualCatalog>();AssetDatabase.CreateAsset(c,path);}
            c.content=Content;c.frames=group.ToArray();EditorUtility.SetDirty(c);
        }
        AssetDatabase.SaveAssets();
    }
    static Sprite[] Resolve(string[] names,Dictionary<string,Sprite> map)=>names.Select(s=>s==null?null:map[s]).ToArray();
    static string Add(List<Tile> tiles,string key,Sprite source,Texture2D texture)
    {
        PixelGridSnap.Snap(texture,Mathf.Max(1,K/2));   // style B: 2x pixel grid (layers line up with the style-B source frames)
        var pixels=texture.GetPixels32();int width=texture.width,height=texture.height,x0=width,y0=height,x1=-1,y1=-1;
        for(int y=0;y<height;y++)for(int x=0;x<width;x++)if(pixels[y*width+x].a>0){x0=Mathf.Min(x0,x);y0=Mathf.Min(y0,y);x1=Mathf.Max(x1,x);y1=Mathf.Max(y1,y);}
        if(x1<0){Object.DestroyImmediate(texture);return null;}
        var pivot=source.pivot-new Vector2(x0,y0);var crop=new Texture2D(x1-x0+1,y1-y0+1,TextureFormat.RGBA32,false);
        crop.SetPixels(texture.GetPixels(x0,y0,crop.width,crop.height));crop.Apply();Object.DestroyImmediate(texture);texture=crop;
        string fingerprint;
        using(var hash=System.Security.Cryptography.SHA256.Create())fingerprint=Convert.ToBase64String(hash.ComputeHash(texture.GetRawTextureData()));
        fingerprint+=":"+texture.width+":"+texture.height+":"+pivot+":"+source.pixelsPerUnit;
        if(tileCache.TryGetValue(fingerprint,out var existing)){Object.DestroyImmediate(texture);return existing;}
        tileCache.Add(fingerprint,key);tiles.Add(new Tile{key=key,source=source,texture=texture,pivot=pivot});return key;
    }
    public static List<Sprite> Frames(SwimAnimation a)
    {
        var list=new List<Sprite>();foreach(var f in typeof(SwimAnimation).GetFields())if(f.FieldType==typeof(Sprite[]))list.AddRange((Sprite[])f.GetValue(a)??Array.Empty<Sprite>());
        foreach(var d in a.depthSizes??Array.Empty<SwimAnimation.FrameSet>())if(d!=null)foreach(var f in typeof(SwimAnimation.FrameSet).GetFields())list.AddRange((Sprite[])f.GetValue(d)??Array.Empty<Sprite>());
        var puffer=a.GetComponent<PufferFx>();if(puffer!=null)foreach(var f in typeof(PufferFx).GetFields())if(f.FieldType==typeof(Sprite[]))list.AddRange((Sprite[])f.GetValue(puffer)??Array.Empty<Sprite>());
        // Species effects can swap to alternate rest/hold/inflation cycles at runtime.
        foreach(var component in a.GetComponents<MonoBehaviour>())if(component!=null)foreach(var field in component.GetType().GetFields())if(field.FieldType==typeof(Sprite[]))list.AddRange((Sprite[])field.GetValue(component)??Array.Empty<Sprite>());
        return list.Where(s=>s!=null).Distinct().OrderBy(s=>AssetDatabase.GetAssetPath(s),StringComparer.Ordinal).ToList();
    }
    static Texture2D Read(Sprite sprite){var t=new Texture2D(2,2,TextureFormat.RGBA32,false);t.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite)));return t;}
    static RectInt Bounds(Color32[] p,int w,int h){int x0=w,y0=h,x1=0,y1=0;for(int y=0;y<h;y++)for(int x=0;x<w;x++)if(p[y*w+x].a>0){x0=Math.Min(x0,x);y0=Math.Min(y0,y);x1=Math.Max(x1,x);y1=Math.Max(y1,y);}return new RectInt(x0,y0,x1-x0+1,y1-y0+1);}
    // HD scale of the frame being built (see Build): K fine pixels per art pixel, outline EW px deep
    public static int K=1,EW=1;
    static bool Edge(Color32[] p,int w,int h,int x,int y)
    {
        if(p[y*w+x].a==0)return false;
        for(int d=1;d<=EW;d++)
            if(x-d<0||y-d<0||x+d>=w||y+d>=h||p[y*w+x-d].a==0||p[y*w+x+d].a==0||p[(y-d)*w+x].a==0||p[(y+d)*w+x].a==0)return true;
        return false;
    }
    // within n px (4-neighbour steps) of an outline pixel
    static bool Near(Color32[] p,int w,int h,int x,int y,int n)
    {
        for(int d=1;d<=n;d++)
            if(x-d>=0&&Edge(p,w,h,x-d,y)||x+d<w&&Edge(p,w,h,x+d,y)||y-d>=0&&Edge(p,w,h,x,y-d)||y+d<h&&Edge(p,w,h,x,y+d))return true;
        return false;
    }
    // Tone levels read by ModularFish.Ramp: outline .06 (.14 on the lit top edge), then
    // deep .30, shadow .45, base .60, light .75, highlight .88, glint 1.
    static readonly float[] Levels={.30f,.45f,.60f,.75f,.88f};
    static float Level(float t){float best=Levels[0];foreach(var l in Levels)if(Mathf.Abs(l-t)<Mathf.Abs(best-t))best=l;return best;}
    static float Step(float t,int by){int i=Array.IndexOf(Levels,t);return i<0?t:Levels[Mathf.Clamp(i+by,0,Levels.Length-1)];}
    static float[] Tones(Color32[] p,int w,int h,RectInt bounds,bool[] body,bool[] eye,string species)
    {
        var tone=new float[p.Length];var outline=new bool[p.Length];var fill=new bool[p.Length];var lum=new float[p.Length];
        var values=new List<float>();
        for(int y=0;y<h;y++)for(int x=0;x<w;x++)
        {
            int j=y*w+x;if(p[j].a==0)continue;
            outline[j]=Edge(p,w,h,x,y);fill[j]=!outline[j]&&!eye[j];
            lum[j]=(p[j].r*.30f+p[j].g*.52f+p[j].b*.18f)/255f;if(fill[j])values.Add(lum[j]);
        }
        values.Sort();float lo=values.Count>0?values[(int)(values.Count*.04f)]:0,hi=values.Count>0?values[Mathf.Min(values.Count-1,(int)(values.Count*.97f))]:1;
        // the goldfish source is already painted in 2.5D (goldfish_25d_art.py): add only a little volume
        float volume=species=="goldfish"||species=="gildfin"?.35f:1f;
        for(int x=0;x<w;x++)
        {
            int top=-1,bot=-1;
            for(int y=0;y<h;y++){int j=y*w+x;if(fill[j]&&body[j]){if(bot<0)bot=y;top=y;}}
            for(int y=0;y<h;y++)
            {
                int j=y*w+x;if(!fill[j])continue;
                float n=Mathf.Clamp01((lum[j]-lo)/Mathf.Max(.05f,hi-lo));
                float u=(x-bounds.xMin)/Mathf.Max(1f,bounds.width-1);
                float t;
                if(body[j]&&top>bot)
                {
                    // rounded body lit from above-front: lit back, bright shine band, side rolling into shadow, darker belly
                    float d=(top-y)/(float)(top-bot);
                    float vol=d<.10f?-.04f:d<.34f?.20f-Mathf.Abs(d-.22f)*.9f:d<.62f?.05f-(d-.34f)*.45f:-.08f-(d-.62f)*.40f;
                    vol-=Mathf.Max(0,.22f-u)*.35f;                       // tail end turns away from the light
                    t=.34f+n*.44f+vol*volume;
                }
                else t=.40f+n*.42f;                                      // fins: thin, light passes through
                tone[j]=Level(t);
            }
        }
        for(int y=0;y<h;y++)for(int x=0;x<w;x++)
        {
            int j=y*w+x;if(p[j].a==0)continue;
            bool up=y+1<h&&outline[j+w],down=y>0&&outline[j-w];
            if(fill[j])
            {
                if(up)tone[j]=Step(tone[j],1);                                       // rim light under the top outline
                else if(down&&body[j]&&tone[j]<.60f)tone[j]=.60f;                   // reflected light on the belly edge
                if(!body[j]&&(x>0&&p[j-1].a==0||x<w-1&&p[j+1].a==0||up||down))tone[j]=Step(tone[j],1); // fin edges glow
                // glints: a few sparkles where the shine band catches the light
                float u=(x-bounds.xMin)/Mathf.Max(1f,bounds.width-1);
                int gx=K>1?x/2:x,gy=K>1?y/2:y;
                if(body[j]&&tone[j]>=.88f&&u>.30f&&u<.85f&&(gx*3+gy*5)%(K>1?11:7)==0)tone[j]=1f;
                // ...and every scale the artist painted in the GLINT key colour (255,216,160)
                if(body[j]&&p[j].r==255&&p[j].g==216&&p[j].b==160)tone[j]=1f;
            }
            else if(outline[j])
            {
                // the top edge of the outline is lit (selective outlining), the rest is near-black
                bool skyAbove=y+1>=h||p[j+w].a==0;bool fillBelow=y>0&&fill[j-w];
                tone[j]=skyAbove&&fillBelow?.14f:.06f;
            }
            else tone[j]=.06f;                                                       // pupil
        }
        return tone;
    }
    static Texture2D Paint(Color32[] p,int w,int h,Func<int,int,int,Color> pixel)
    {
        var values=new Color32[p.Length];for(int y=0;y<h;y++)for(int x=0;x<w;x++)if(p[y*w+x].a>0)values[y*w+x]=pixel(x,y,y*w+x);
        var t=new Texture2D(w,h,TextureFormat.RGBA32,false);t.SetPixels32(values);t.Apply();return t;
    }
    static Texture2D Special(Color32[] p,int w,int h,RectInt bounds,bool[] body,bool[] eyes,string name)
    {
        // Art-directed native-pixel adaptation of the two generated concepts. Curves are quantized to
        // intentional clusters on the existing silhouette so every animation/depth frame stays aligned.
        bool moon=name=="moonveil";Color dark=Hex(moon?"292344":"542B32"),mid=Hex(moon?"6560AA":"E99A3F"),light=Hex(moon?"AFCFDA":"FFE4A1"),accent=Hex(moon?"F1EDDC":"A94F32");
        return Paint(p,w,h,(x,y,j)=>
        {
            if(eyes[j])return (Color)p[j];if(Edge(p,w,h,x,y))return dark;
            float u=(x-bounds.xMin)/Mathf.Max(1f,bounds.width-1),v=(y-bounds.yMin)/Mathf.Max(1f,bounds.height-1);
            if(!body[j])return ((x+y)%5==0||v>.76f)?light:Color.Lerp(dark,mid,.72f);
            float luminance=Mathf.Max(p[j].r,Mathf.Max(p[j].g,p[j].b))/255f;Color c=luminance>.85f?Color.Lerp(mid,light,.50f):luminance>.50f?mid:Color.Lerp(dark,mid,.5f);
            if(u<.77f&&v>.30f&&v<.73f)
            {
                if(moon){float band=u+(.5f-v)*(.5f-v)*.6f;if(Mathf.Repeat(band,.16f)<.037f)c=accent;if((x*7+y*13)%41==0)c=light;}
                else {float dx=(u-.53f)*1.5f,dy=v-.51f;float r=Mathf.Sqrt(dx*dx+dy*dy);if(r<.09f)c=light;else if(r>.14f&&r<.18f)c=accent;else if(Mathf.Repeat(u+v*v*.6f,.18f)<.036f)c=accent;}
            }
            return c;
        });
    }
    static Dictionary<string,Sprite> Atlas(string species,List<Tile> tiles)
    {
        var atlas=new Texture2D(2,2,TextureFormat.RGBA32,false);var rects=atlas.PackTextures(tiles.Select(t=>t.texture).ToArray(),2,4096,false);
        var meta=new SpriteMetaData[tiles.Count];
        for(int i=0;i<tiles.Count;i++)
        {
            var t=tiles[i];var r=rects[i];int w=Mathf.RoundToInt(r.width*atlas.width),h=Mathf.RoundToInt(r.height*atlas.height);
            if(w!=t.texture.width||h!=t.texture.height)throw new Exception("Atlas would downsample native art: "+species);
            meta[i]=new SpriteMetaData{name=t.key,rect=new Rect(Mathf.RoundToInt(r.x*atlas.width),Mathf.RoundToInt(r.y*atlas.height),w,h),alignment=(int)SpriteAlignment.Custom,pivot=new Vector2(t.pivot.x/w,t.pivot.y/h)};
        }
        string path=Root+"/"+species+".png";File.WriteAllBytes(path,atlas.EncodeToPNG());Object.DestroyImmediate(atlas);AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Multiple;importer.spritePixelsPerUnit=tiles[0].source.pixelsPerUnit;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=4096;
        var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);settings.spriteMeshType=SpriteMeshType.FullRect;importer.SetTextureSettings(settings);
        #pragma warning disable 618
        importer.spritesheet=meta;
        #pragma warning restore 618
        importer.SaveAndReimport();return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s=>s.name);
    }
}
