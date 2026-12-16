using System;
using UnityEngine;

// Content-only phenotypes. No additional allele IDs, rarity rolls or runtime randomness.
public static class OffspringExpansionContent
{
    static OffspringVisualContent.Recipe R(string name,int b,int s,int f,int p,int e,int fx,string family=null,bool hidden=false)
        =>new OffspringVisualContent.Recipe{name=name,body=b,secondary=s,fin=f,pattern=p,eye=e,effect=fx,
            specialSpecies=family,hiddenDiscovery=hidden,tier=family!=null?"Special":fx>=2?"Ultra-Rare":"Rare",
            parentHint=family==null?"Inherit the displayed body, pattern, eye and effect alleles.":family.EndsWith("moonveil")?
                "Goldfish: Spots carrier + Bands carrier; SoftGlow carrier; inherit this body/eye/effect. Existing Moonveil roll.":
                "Goldfish: Amber carrier + Gold carrier; Marble carrier; inherit this body/eye/effect. Existing Sunflare roll."};
    public static OffspringVisualContent.Recipe[] Recipes()=>new[]{
        R("Pearl Filigree",13,6,9,6,1,1),R("Coral Rosette",1,13,2,4,2,1),R("Violet Chevron",4,8,5,5,3,1),
        R("Aurora Ribbon",9,8,6,6,2,2),R("Midnight Comet",14,15,8,7,3,3),R("Opal Mosaic",15,4,13,4,1,2),
        R("Rosemoon",2,13,4,3,2,1,"goldfish_moonveil"),R("Auroraveil",9,8,6,3,3,2,"goldfish_moonveil",true),
        R("Crownflare",12,13,0,4,2,1,"goldfish_sunflare"),R("Eclipseflare",14,15,5,4,3,3,"goldfish_sunflare",true)};

    public static void Parents(OffspringVisualContent.Recipe r,out FishGenome a,out FishGenome b)
    {
        a=r.Genome("goldfish");b=a.Copy();a.specialSpecies=b.specialSpecies=null;
        if(r.specialSpecies.EndsWith("moonveil"))
        {a.pattern=new FishAlleles(2,2);b.pattern=new FishAlleles(3,3);a.effect=new FishAlleles(1,r.effect);}
        else {a.bodyColor=new FishAlleles(0,r.body);b.bodyColor=new FishAlleles(12,r.body);}
        a.rarity=FishGenetics.Classify(a);b.rarity=FishGenetics.Classify(b);
    }
    public static Texture2D Paint(Color32[] source,int w,int h,RectInt bounds,bool[] body,bool[] eyes,OffspringVisualContent.Recipe r,int layer)
    {
        var output=new Color32[source.Length];var content=OffspringContentBuilder.Content;
        var genes=r.Genome("goldfish").Visual;
        Color baseColor=content.ColorFor(genes,1),accent=content.ColorFor(genes,2),fin=content.ColorFor(genes,3);
        for(int y=0;y<h;y++)for(int x=0;x<w;x++)
        {
            int j=y*w+x;if(source[j].a==0)continue;
            float u=(x-bounds.xMin)/Mathf.Max(1f,bounds.width-1),v=(y-bounds.yMin)/Mathf.Max(1f,bounds.height-1);
            // one full art pixel deep, like the dark outline in the source art
            bool edge=IsEdge(source,w,h,x,y);
            bool near=false;for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)
                if(x+dx>=0&&x+dx<w&&y+dy>=0&&y+dy<h&&eyes[(y+dy)*w+x+dx])near=true;
            // Tail-tip notch or scalloping stays inside the source silhouette/bounds.
            bool cut=!body[j]&&u<.16f&&(r.body%2==0?Mathf.Abs(v-.5f)<(.16f-u)*.65f:(x+y)%7<2&&edge);
            float l=source[j].r*.30f/255+source[j].g*.52f/255+source[j].b*.18f/255;
            float shade=l<.18f?.25f:l<.40f?.55f:l<.65f?.78f:1;
            // bold marks: diagonal bands, rings, or staggered 2x2 spots (no thin hatching)
            bool mark=body[j]&&!near&&!edge&&u<.77f&&v>.30f&&v<.74f&&
                (r.body%3==0?(x+y/2)%9<2:r.body%3==1?((x%9-4)*(x%9-4)+(y%7-3)*(y%7-3)>=7&&(x%9-4)*(x%9-4)+(y%7-3)*(y%7-3)<=12):(x+((y/4)%2)*3)%6<2&&y%4<2);
            // tone (see ModularFish.Ramp / OffspringContentBuilder.Tones): the source's own light, in 6 steps
            float tn=l<.22f?.30f:l<.34f?.45f:l<.46f?.60f:l<.60f?.75f:l<.80f?.88f:1f;
            bool litTop=edge&&y+1<h&&source[j+w].a==0&&y>0&&source[j-w].a>0;
            // the fill pixel just inside the outline: glow / iridescence go here so the outline stays crisp
            bool inner=!edge&&(IsEdge(source,w,h,x-1,y)||IsEdge(source,w,h,x+1,y)||IsEdge(source,w,h,x,y-1)||IsEdge(source,w,h,x,y+1));
            Color c=Color.clear;
            // tones for ModularFish's gradient map: near-black outline (lit along the top), fins and marks shaded
            if(layer==0){if((edge||eyes[j])&&!cut)c=litTop&&!eyes[j]?new Color(.14f,.14f,.14f):new Color(.06f,.06f,.06f);}
            if(layer==3&&!body[j]&&!edge&&!near&&!cut){float f=Mathf.Clamp(tn,.45f,.88f);if((x+2*y)%7==0)f=Mathf.Max(.30f,f-.15f);c=new Color(f,f,f);}
            if(layer==4&&mark){float f=Mathf.Clamp(tn,.45f,.88f);c=new Color(f,f,f,1);}
            if(layer==5&&near)c=eyes[j]?new Color(.065f,.055f,.085f):r.eye==1?new Color(1,.78f,.57f):r.eye==2?new Color(.75f,1,.86f):new Color(.90f,.78f,1);
            if(layer==6&&!near&&(r.effect==3?body[j]&&(x*7+y*11)%47==0:inner&&v>.55f))
                c=r.effect==2?Color.Lerp(new Color(.65f,.85f,1,.48f),new Color(1,.68f,.88f,.48f),(x%9)/8f):new Color(1,1,1,r.effect==1?.3f:.9f);
            if(layer<0&&!cut)
            {
                // Special morphs keep the source's 2.5D volume: six light steps instead of four, and the
                // source's shine / glint pixels stay as bright highlights (goldfish_25d_art.py).
                // gradient-mapped like the gene layers: hue-shifted shadows, warm highlights, glints, crisp outline
                c=near?(eyes[j]?new Color(.065f,.055f,.085f):Color.white):edge?Ramp(litTop?.14f:.06f,baseColor):Ramp(tn,body[j]?baseColor:fin);
                if(mark)c=Ramp(Mathf.Clamp(tn,.60f,.88f),accent);
                if(!near&&r.effect>=2&&(inner||(body[j]&&(x*7+y*11)%47==0)))c=Color.Lerp(c,new Color(.8f,.95f,1),.65f);
                c.a=1;
            }
            output[j]=c;
        }
        var t=new Texture2D(w,h,TextureFormat.RGBA32,false);t.SetPixels32(output);t.Apply();return t;
    }

    // C# twin of ModularFish.shader's Ramp (keep them in step): tone -> colour through a gene colour.
    public static Color Ramp(float g,Color tint)
    {
        Vector3 T=V(tint.linear),warm=new Vector3(1f,.92f,.74f),one=Vector3.one,L=new Vector3(.3f,.55f,.15f);
        float lt=Vector3.Dot(T,L);
        float mx=Mathf.Max(T.x,Mathf.Max(T.y,T.z)),chroma=(mx-Mathf.Min(T.x,Mathf.Min(T.y,T.z)))/Mathf.Max(mx,.02f);
        T=Sat(Vector3.LerpUnclamped(new Vector3(lt,lt,lt),T,1.45f+2.6f*Mathf.Clamp01(1f-chroma*2.5f)));
        T*=1f+1.3f*Mathf.Clamp01(1f-lt/.22f);
        T=Sat(T*1.12f+one*.02f);
        Vector3 rich=Sat(Vector3.Scale(T,T)/Mathf.Max(Vector3.Dot(T,L),.02f)*.55f+T*.45f);
        Vector3 c;
        if(g<.20f)c=new Vector3(.012f,.006f,.022f)+Vector3.Scale(T,T)*.02f;
        else if(g<.375f)c=rich*.34f+new Vector3(.010f,.008f,.030f);
        else if(g<.525f)c=rich*.62f+new Vector3(.006f,.006f,.020f);
        else if(g<.675f)c=Vector3.Lerp(rich,T,.5f)*.92f;
        else if(g<.815f)c=Sat(T*1.06f);
        else if(g<.94f)c=Sat(Vector3.Lerp(T,warm,.34f)*1.10f);
        else c=Vector3.Lerp(warm,one,.65f);
        return new Color(c.x,c.y,c.z,1).gamma;
    }
    static Vector3 Sat(Vector3 v)=>new Vector3(Mathf.Clamp01(v.x),Mathf.Clamp01(v.y),Mathf.Clamp01(v.z));
    static Vector3 V(Color c)=>new Vector3(c.r,c.g,c.b);
    static bool IsEdge(Color32[] p,int w,int h,int x,int y)
    {
        if(x<0||y<0||x>=w||y>=h||p[y*w+x].a==0)return false;
        // a whole art pixel deep (K fine px): the 480x270 game camera shows one colour per art pixel,
        // so a half-pixel outline next to a light fin shade read as no outline at all
        for(int d=1;d<=Mathf.Max(1,OffspringContentBuilder.K);d++)
            if(x-d<0||y-d<0||x+d>=w||y+d>=h||p[y*w+x-d].a==0||p[y*w+x+d].a==0||p[(y-d)*w+x].a==0||p[(y+d)*w+x].a==0)return true;
        return false;
    }
}
