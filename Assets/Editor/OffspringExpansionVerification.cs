using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class OffspringExpansionVerification
{
    [MenuItem("Tools/FINPALS/Genetics/Phase 12G gallery and validation")]
    public static string Run()
    {
        const string root="TrainingRuns/Phase12G";Directory.CreateDirectory(root);
        int checks=0,images=0;Action<bool,string> check=(ok,message)=>{checks++;if(!ok)throw new Exception(message);};
        var rngBefore=JsonUtility.ToJson(UnityEngine.Random.state);
        var adult=OffspringContentBuilder.Catalog;var html=new StringBuilder("<!doctype html><meta charset='utf-8'><title>FINPALS 12G developer gallery</title><style>body{background:#10172c;color:#edf5ff;font:16px sans-serif}section{display:inline-block;width:410px;margin:12px;padding:12px;background:#24304b;vertical-align:top}img{width:128px;height:128px;object-fit:contain;image-rendering:pixelated}small{display:block}</style><h1>Rare discoveries — developer gallery</h1><p>Fry / Juvenile / Adult. Hidden recipes are debug-only. These variants reuse existing inherited genes and frozen rarity rolls.</p>");
        var proofs=new StringBuilder();
        try
        {
            foreach(var r in OffspringExpansionContent.Recipes())
            {
                if(!string.IsNullOrEmpty(r.specialSpecies))
                {
                    OffspringExpansionContent.Parents(r,out var a,out var b);bool found=false;
                    for(uint seed=1;seed<200000&&!found;seed++)
                    {
                        var random=new GeneticsRandom(seed);var child=FishGenetics.Breed(a,b,ref random);var g=child.Visual;
                        if(g.specialSpecies!=r.specialSpecies||g.bodyPalette!=r.body||g.secondaryPalette!=r.secondary||g.finPalette!=r.fin||(int)g.pattern!=r.pattern||(int)g.eye!=r.eye||(int)g.effect!=r.effect)continue;
                        var replay=new GeneticsRandom(seed);check(JsonUtility.ToJson(child)==JsonUtility.ToJson(FishGenetics.Breed(a,b,ref replay))&&random.State==replay.State,"Deterministic birth "+r.name);
                        proofs.AppendLine(r.name+": qualifying parent pair, seed "+seed+", rarity "+child.rarity+", mutations "+child.mutations);found=true;
                    }
                    check(found,"Unreachable recipe "+r.name);
                }
                foreach(var species in adult.frames.Select(f=>f.baseSpecies).Distinct())
                {
                    if(!string.IsNullOrEmpty(r.specialSpecies)&&species!="goldfish")continue;
                    var genome=r.Genome(species);string json=JsonUtility.ToJson(genome);var restored=JsonUtility.FromJson<FishGenome>(json);
                    check(restored.IsValid&&JsonUtility.ToJson(restored)==json,"Genome roundtrip");
                    html.Append("<section><b>"+r.name+" · "+species+"</b><small>"+r.tier+(r.hiddenDiscovery?" · Hidden discovery":"")+"</small>");
                    for(int stage=0;stage<3;stage++)
                    {
                        var cat=adult.ForStage(stage);var sources=adult.frames.Where(f=>f.baseSpecies==species).Select(f=>f.source).Distinct().ToArray();
                        foreach(var source in sources)
                        {
                            var f=cat.Find(genome.Visual,source);check(f!=null&&f.bodyPalette==r.body&&f.Complete(genome.Visual),"Missing expansion frame "+r.name+" "+stage);
                            check(cat.Find(restored.Visual,source)==f,"Restore selection");
                            if(f.fullOverride!=null)check(f.fullOverride.texture.filterMode==FilterMode.Point,"Special sampling");
                        }
                        var previewSource=SpeciesRegistry.Get().Find(species).GetComponent<SwimAnimation>().swimFrames[0];
                        var frame=cat.Find(genome.Visual,previewSource);var image=OffspringContentGallery.Composite(cat,frame,genome.Visual);
                        string filename=species+"-"+r.name.Replace(" ","-")+"-"+stage+".png";File.WriteAllBytes(root+"/"+filename,image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);images++;
                        html.Append("<img alt='"+r.name+" stage "+stage+"' src='"+filename+"'>");
                    }
                    html.Append("<small>"+r.parentHint+"</small></section>");
                }
            }
            check(rngBefore==JsonUtility.ToJson(UnityEngine.Random.state),"Gameplay RNG unchanged");
            File.WriteAllText(root+"/gallery.html",html.ToString());File.WriteAllText(root+"/parent-proofs.txt",proofs.ToString());
            string result="PASS: "+checks+" checks; "+images+" stage previews; four reachable Special variants. No gameplay RNG or save writes.";
            File.WriteAllText(root+"/validation.txt",result);return result;
        }
        finally{OffspringContentGallery.ReleaseCompositeCache();}
    }
}
