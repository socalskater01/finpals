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
            bool edge=x==0||y==0||x==w-1||y==h-1||source[j-1].a==0||source[j+1].a==0||source[j-w].a==0||source[j+w].a==0;
            bool near=false;for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)
                if(x+dx>=0&&x+dx<w&&y+dy>=0&&y+dy<h&&eyes[(y+dy)*w+x+dx])near=true;
            // Tail-tip notch or scalloping stays inside the source silhouette/bounds.
            bool cut=!body[j]&&u<.16f&&(r.body%2==0?Mathf.Abs(v-.5f)<(.16f-u)*.65f:(x+y)%7<2&&edge);
            float l=source[j].r*.30f/255+source[j].g*.52f/255+source[j].b*.18f/255;
            float shade=l<.18f?.25f:l<.40f?.55f:l<.65f?.78f:1;
            bool mark=body[j]&&!near&&u<.77f&&v>.30f&&v<.74f&&
                (r.body%3==0?(x+y/2)%9<2:r.body%3==1?((x%9-4)*(x%9-4)+(y%7-3)*(y%7-3)>=7&&(x%9-4)*(x%9-4)+(y%7-3)*(y%7-3)<=12):(x+y/3)%8==0||(x-y/3+100)%13==0);
            Color c=Color.clear;
            if(layer==0){if((edge||eyes[j])&&!cut)c=new Color(shade,shade,shade);}
            if(layer==3&&!body[j]&&!edge&&!near&&!cut)c=new Color(shade,shade,shade)*(((x+2*y)%7==0)?.72f:1);
            if(layer==4&&mark)c=new Color(1,1,1,.8f);
            if(layer==5&&near)c=eyes[j]?new Color(.065f,.055f,.085f):r.eye==1?new Color(1,.78f,.57f):r.eye==2?new Color(.75f,1,.86f):new Color(.90f,.78f,1);
            if(layer==6&&!near&&(r.effect==3?body[j]&&(x*7+y*11)%47==0:edge&&v>.55f))
                c=r.effect==2?Color.Lerp(new Color(.65f,.85f,1,.48f),new Color(1,.68f,.88f,.48f),(x%9)/8f):new Color(1,1,1,r.effect==1?.3f:.9f);
            if(layer<0&&!cut)
            {
                c=near?(eyes[j]?new Color(.065f,.055f,.085f):Color.white):edge?baseColor*.3f:(body[j]?baseColor:fin)*shade;
                if(mark)c=accent;
                if(!near&&body[j]&&v>.63f)c=Color.Lerp(c,Color.white,.16f);
                if(!near&&r.effect>=2&&(edge||(body[j]&&(x*7+y*11)%47==0)))c=Color.Lerp(c,new Color(.8f,.95f,1),.65f);
                c.a=1;
            }
            output[j]=c;
        }
        var t=new Texture2D(w,h,TextureFormat.RGBA32,false);t.SetPixels32(output);t.Apply();return t;
    }
}
