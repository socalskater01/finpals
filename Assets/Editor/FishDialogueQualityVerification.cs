using System;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEditor;

public static class FishDialogueQualityVerification
{
    const long Now = 1800000000000;
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) throw new InvalidOperationException("Run in idle Edit mode.");
        UtilityTeacherFreeze.Verify();
        int checks = 0; Action<bool,string> check = (ok, what) => { if (!ok) throw new Exception("Dialogue quality: " + what); checks++; };
        var rng = UnityEngine.Random.state; string save = PlayerPrefs.GetString("pf_tank_v1", "");
        var settings = new FishDialogueSettings(); var resolver = new FishDialogueIntentResolver(settings); var generator = new TemplateDialogueGenerator();
        var d = FishDialogueVerification.State();
        Func<FishObservationData, FishDialogueContext> context = x => new FishDialogueContext(FishObservation.FromData(x), Now, idle:true);
        d.hunger = 7; d.bold = 9; var bold = context(d); d.bold = 1; var shy = context(d);
        check(generator.Generate(bold,resolver.Resolve(bold),0,null).Text != generator.Generate(shy,resolver.Resolve(shy),0,null).Text,"bold/shy hunger");
        d = FishDialogueVerification.State(); d.social = 9; d.nearbyFish = new[] { new NearbyFishObservation("friend","betta",1,FishLifeStage.Adult,true,new FishRelationship { otherFishId="friend",affinity=8 }) };
        check(resolver.Resolve(context(d)).Type == FishDialogueIntentType.CommentOnFriend,"social bond");
        d.social=1; check(resolver.Resolve(context(d)).Type == FishDialogueIntentType.FeelingIndependent,"independent bond");
        d = FishDialogueVerification.State();
        foreach (bool positive in new[]{true,false})
        {
            var m = new FishMemory { memoryId="real",subjectFishId=d.fishId,timestampUnixMs=Now-60000,importance=7,
                type=positive?FishMemoryType.FedByPlayer:FishMemoryType.StartledByPlayer,valence=positive?FishMemoryValence.Positive:FishMemoryValence.Negative };
            var c=new FishDialogueContext(FishObservation.FromData(d),Now,new[]{m});
            check(resolver.Resolve(c).Type == (positive?FishDialogueIntentType.RememberPositivePlayerEvent:FishDialogueIntentType.RememberNegativePlayerEvent),"memory valence");
        }
        foreach (var kind in new[]{FishGameplayEventType.FishFed,FishGameplayEventType.FishSoothed,FishGameplayEventType.FishStartled})
        foreach (long age in new[]{0L,15000L,15001L,180000L,-1L})
        {
            var e=new FishGameplayEvent(kind,d.fishId,eventId:"real-event",timestampUnixMs:Now-age);
            var c=new FishDialogueContext(FishObservation.FromData(d),Now,recentEvent:e);
            var i=resolver.Resolve(c); check(i.Important == (age>=0 && age<=15000),"bounded event reaction "+kind+"/"+age);
            if(i.Important)check(i.Tier==FishDialogueTier.High,"confirmed high tier");
        }
        var idleContext=context(d); var idle=resolver.Resolve(idleContext); var pacing=new FishDialoguePacing(d.fishId,0,settings);
        check(!pacing.CanSpeak(idle,179),"initial idle silence");
        check(pacing.Commit(idle,generator.Generate(idleContext,idle,0,null),200),"eventual idle allowed");
        check(!pacing.CanSpeak(idle,559)&&pacing.CanSpeak(idle,560),"idle waits six minutes per fish");
        var tank = new FishDialogueTankPacing(settings); tank.Commit(200);
        check(!tank.CanSpeak(idle,379)&&tank.CanSpeak(idle,380),"tank low tier silence");
        d.hunger=10; var high=resolver.Resolve(context(d));
        check(high.Tier==FishDialogueTier.High && !tank.CanSpeak(high,244)&&tank.CanSpeak(high,245),"high tier still spaced");
        d.hunger=0; d.energy=2; var medium=resolver.Resolve(context(d));
        check(medium.Tier==FishDialogueTier.Medium && !tank.CanSpeak(medium,274)&&tank.CanSpeak(medium,275),"medium spacing");
        d=FishDialogueVerification.State();d.curiosity=9;
        d.objects=new[]{new FishObjectObservation("decoration",FishObjectCategory.Castle,Vector2.one,1,true)};
        var objContext=context(d); var obj=resolver.Resolve(objContext); pacing=new FishDialoguePacing(d.fishId,0,settings);
        check(pacing.Commit(obj,generator.Generate(objContext,obj,0,null),20),"observed object comment");
        check(!pacing.CanSpeak(obj,500)&&pacing.CanSpeak(obj,620),"same object intent ten-minute restraint");
        var stale=new FishDialogueContext(FishObservation.FromData(d),Now+5000);
        check(resolver.Resolve(stale).Type==FishDialogueIntentType.None,"stale object ignored");
        var a=FishDialogueVerification.State(); a.fishId="a"; a.trust=8; a.social=8;
        var b=FishDialogueVerification.State(); b.fishId="b"; b.trust=8; b.social=8;
        check(FishDialogueGreeting.Prefer(FishObservation.FromData(a),FishObservation.FromData(b)),"greeting deterministic tie");
        b.trust=9; check(FishDialogueGreeting.Prefer(FishObservation.FromData(b),FishObservation.FromData(a)),"greeting trust preference");
        var greeting=resolver.Resolve(new FishDialogueContext(FishObservation.FromData(a),Now,greeting:true));
        var gp=new FishDialoguePacing("a",0); gp.Commit(greeting,new FishDialogueLine("greeting","Hello.",FishDialogueTone.Neutral),20);
        check(!gp.CanSpeak(greeting,30),"ineligible greeter filtered");
        check(settings.Duration("Hello.")>=2&&settings.Duration("Hello.")<=3,"short duration");
        check(settings.Duration("Could I have a small snack?")>=3&&settings.Duration("Could I have a small snack?")<=4,"normal duration");
        check(settings.Duration("One two three four five six seven eight nine ten")>=4&&settings.Duration("One two three four five six seven eight nine ten")<=5,"long duration");
        var memoryEvidence = new FishMemory { memoryId="tank-memory", subjectFishId=d.fishId,timestampUnixMs=Now-1000,importance=7,
            type=FishMemoryType.StartledByPlayer,valence=FishMemoryValence.Negative };
        var mc = new FishDialogueContext(FishObservation.FromData(d),Now,new[]{memoryEvidence});
        var mi=resolver.Resolve(mc); tank=new FishDialogueTankPacing(settings); tank.Commit(20,mi);
        check(!tank.CanSpeak(mi,199)&&tank.CanSpeak(mi,200),"memory restraint shared by the entire tank");
        var lastLine=generator.Generate(mc,mi,0,null);
        var alternate=generator.Generate(mc,mi,0,null,lastLine);
        check(alternate!=null&&alternate.Text!=lastLine.Text&&alternate.TemplateId!=lastLine.TemplateId,"no adjacent tank-wide line repeat");
        check(generator.Generate(mc,mi,0,new[]{alternate.TemplateId},lastLine)==null,"silence when both alternatives repeat");
        var review = new StringBuilder(); int lines=0, unsupported=0;
        foreach(FishDialogueIntentType type in Enum.GetValues(typeof(FishDialogueIntentType)))
        foreach(FishDialogueTone tone in Enum.GetValues(typeof(FishDialogueTone)))
        foreach(var line in FishDialogueTemplateLibrary.Lines(type,tone))
        {
            lines++; review.AppendLine(line.TemplateId+" | "+line.Text);
            string text=line.Text.ToLowerInvariant();
            bool safe=!new[]{"yesterday","best friend","enemy","mate","partner","runtime","utility","intent","um...","you know,","i ate"}.Any(x=>text.Contains(x));
            if(!safe)unsupported++;
            check(safe,"content claim/gimmick review "+line.TemplateId);
            check(line.Text.Split(' ').Length<=12&&line.Text.Count(x=>x=='!')<=1,"short restrained punctuation");
        }
        check(lines==216&&unsupported==0,"all content reviewed");
        var cached=FishDialogueTemplateLibrary.Lines(FishDialogueIntentType.RequestFood,FishDialogueTone.Shy);
        for(int i=0;i<10000;i++) if(!ReferenceEquals(cached,FishDialogueTemplateLibrary.Lines(FishDialogueIntentType.RequestFood,FishDialogueTone.Shy)))throw new Exception("uncached templates");
        check(ReferenceEquals(cached,FishDialogueTemplateLibrary.Lines(FishDialogueIntentType.RequestFood,FishDialogueTone.Shy)),"template objects reused after warmup");
        // Moving anchors cover edges/overlap and subpixel motion; presentation does not depend on sprite scale.
        foreach(int width in new[]{1920,2340,2400}) for(int n=0;n<1200;n++)
        {
            var anchor=new Vector2((n*31)% (width+200)-100,(n*47)%1280-100);
            var safe=new Rect(20,132,width-40,816); var rect=FishSpeechBubble.Place(anchor,new Vector2(420,120),safe,55);
            check(rect.xMin>=safe.xMin&&rect.xMax<=safe.xMax&&rect.yMin>=safe.yMin&&rect.yMax<=safe.yMax,"moving/edge anchor "+width);
        }
        // A quiet 15-minute visit with 11 fish, independent of real-time test speed.
        var quietTelemetry=new FishDialogueTelemetry(); tank=new FishDialogueTankPacing(settings);
        var clocks=Enumerable.Range(0,11).Select(i=>new FishDialoguePacing("quiet"+i,0,settings)).ToArray();
        for(int t=0;t<=900;t+=2)
        {
            for(int f=0;f<11;f++)
            {
                var s=FishDialogueVerification.State();s.fishId="quiet"+f;var c=context(s);var intent=resolver.Resolve(c);
                quietTelemetry.Opportunity();var why=clocks[f].Suppression(intent,t);
                if(why==FishDialogueSuppression.None&&!tank.CanSpeak(intent,t))why=FishDialogueSuppression.GlobalSpacing;
                if(why!=FishDialogueSuppression.None){quietTelemetry.Suppress(why);continue;}
                var line=generator.Generate(c,intent,clocks[f].Sequence,clocks[f].RecentTemplates,tank.LastLine);
                if(line==null){quietTelemetry.Suppress(FishDialogueSuppression.Repetition);continue;}
                quietTelemetry.Show(intent,line,clocks[f],t);check(clocks[f].Commit(intent,line,t),"quiet commit");tank.Commit(t,intent,line);
            }
        }
        check(quietTelemetry.Shown>=1&&quietTelemetry.Shown<=5,"quiet tank is mostly silent");
        check(UnityEngine.Random.state.Equals(rng)&&PlayerPrefs.GetString("pf_tank_v1","")==save,"passive quality verification");
        UtilityTeacherFreeze.Verify();
        System.IO.File.WriteAllText("Captures/phase7-content-review.txt",review.ToString());
        System.IO.File.WriteAllText("Captures/phase7-quiet-simulation.txt","900 simulated seconds; 11 fish; no event injection.\n"+quietTelemetry.Report());
        return "PASS: "+checks+" dialogue quality checks; 216 templates; unsupported/fabricated claims detected="+unsupported+"; quiet 900s/11 fish bubbles="+quietTelemetry.Shown;
    }
}


