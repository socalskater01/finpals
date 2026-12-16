using System;

using System.Collections.Generic;

using System.Linq;

using TMPro;

using UnityEngine;

using UnityEngine.UI;



// Passive confirmed-birth presentation. Never creates genes, spends currency or draws random numbers.

public sealed class FishHatchReveal : MonoBehaviour

{

    public sealed class Notice

    {

        public string id,name,species,features;public FishRarity rarity;public int mutations;

        public int Strength=>rarity==FishRarity.Special?3:rarity==FishRarity.UltraRare?2:rarity==FishRarity.Rare?1:0;

        public string RarityLabel=>FishRarityStyle.Label(rarity);

    }

    // Only the synchronous birth invitation is suppressed; later manual taps remain normal.

    static string birthInvitation; static int birthFrame=-1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]

    static void ResetInvitation(){birthInvitation=null;birthFrame=-1;}

    public static bool ConsumeBirthInvitation(FishState fish)

    {

        bool match=Time.frameCount==birthFrame&&fish.GetComponent<FishIdentity>()?.Id==birthInvitation;

        if(match)ResetInvitation();return match;

    }

    readonly Queue<Notice> pending=new Queue<Notice>();readonly Queue<string> recent=new Queue<string>();

    GameObject owned;RectTransform panel;CanvasGroup group;Image box;TMP_Text heading,details,traits,ornament;

    readonly Image[] glints=new Image[5];

    float age=-1;Notice current;

    public Notice Current=>current;

    public int ReceivedCount{get;private set;}

    public int ShownCount{get;private set;}

    void OnEnable(){FishGameplayEvents.Occurred-=OnEvent;FishGameplayEvents.Occurred+=OnEvent;}

    void OnDisable(){FishGameplayEvents.Occurred-=OnEvent;pending.Clear();recent.Clear();ResetInvitation();current=null;age=-1;if(owned!=null)Destroy(owned);owned=null;}

    public static Notice Describe(FishController fish)

    {

        var genome=fish.GetComponent<FishGeneticsComponent>()?.Export();if(genome==null||!genome.IsValid)return null;

        string species=SpeciesRegistry.Get()?.Find(genome.baseSpecies)?.displayName??genome.baseSpecies;

        if(genome.specialSpecies=="goldfish_moonveil")species="Moonveil";else if(genome.specialSpecies=="goldfish_sunflare")species="Sunflare";

        // Reveal a cosmetic discovery only after birth; parent recipes stay developer-only.

        var content=fish.GetComponent<ModularFishVisual>()?.catalog?.content;

        if(!string.IsNullOrEmpty(genome.specialSpecies)&&content?.recipes!=null)

        {

            var genes=genome.Visual;

            var discovered=content.recipes.FirstOrDefault(r=>r.specialSpecies==genes.specialSpecies&&r.body==genes.bodyPalette&&r.secondary==genes.secondaryPalette&&r.fin==genes.finPalette&&r.pattern==(int)genes.pattern&&r.eye==(int)genes.eye&&r.effect==(int)genes.effect);

            if(discovered!=null)species=discovered.name;

        }

        string mutation=genome.mutations==0?"No new mutations":genome.mutations+" mutation"+(genome.mutations==1?"":"s");

        return new Notice{id=fish.GetComponent<FishIdentity>()?.Id,name=fish.State.fishName,species=species,rarity=genome.rarity,mutations=genome.mutations,

            features=mutation+" · "+genome.Visual.pattern+" · "+genome.Visual.eye+" eyes"+(genome.Visual.effect==FishEffect.None?"":" · "+genome.Visual.effect.ToString().Replace("SoftGlow","Soft glow"))};

    }

    void OnEvent(FishGameplayEvent e)

    {

        if(e.Type!=FishGameplayEventType.FishBorn||recent.Contains(e.SubjectFishId))return;

        var fish=FishController.All.FirstOrDefault(f=>f!=null&&f.GetComponent<FishIdentity>()?.Id==e.SubjectFishId);if(fish==null)return;

        var notice=Describe(fish);if(notice==null)return;recent.Enqueue(notice.id);if(recent.Count>64)recent.Dequeue();

        if(pending.Count>=8)pending.Dequeue();pending.Enqueue(notice);ReceivedCount++;birthInvitation=notice.id;birthFrame=Time.frameCount;

    }

    TMP_Text Label(string name,int y,int height,FinpalsTypography.Role role)

    {

        var rect=PixelUI.Rect(name,panel,10,y,320,height);var t=rect.gameObject.AddComponent<TextMeshProUGUI>();FinpalsTypography.Apply(t,role);

        t.text="";t.richText=false;t.textWrappingMode=TextWrappingModes.NoWrap;t.alignment=TextAlignmentOptions.Center;t.overflowMode=TextOverflowModes.Ellipsis;t.raycastTarget=false;return t;

    }

    void Build()

    {

        var canvas=PixelUI.CreateCanvas("Hatch reveal",115);owned=canvas.gameObject;group=owned.AddComponent<CanvasGroup>();group.blocksRaycasts=false;group.interactable=false;

        box=PixelUI.Box("Hatch banner",canvas.transform,0,0,340,92,PixelUI.BG,PixelUI.LINE);panel=box.rectTransform;

        panel.anchorMin=panel.anchorMax=panel.pivot=new Vector2(.5f,0);panel.anchoredPosition=new Vector2(0,10);

        heading=Label("Hatch heading",5,16,FinpalsTypography.Role.DisplayMedium);details=Label("Hatch identity",25,16,FinpalsTypography.Role.BodyMedium);traits=Label("Hatch traits",45,14,FinpalsTypography.Role.BodySmall);ornament=Label("Hatch sparkle",73,14,FinpalsTypography.Role.BodySmall);

        for(int i=0;i<glints.Length;i++){glints[i]=PixelUI.Fill("Hatch glint",panel,169+(i-2)*15,66,2,2,PixelUI.LINE);glints[i].rectTransform.localRotation=Quaternion.Euler(0,0,45);}

        foreach(var graphic in owned.GetComponentsInChildren<Graphic>(true))graphic.raycastTarget=false;

    }

    void Update()

    {

        if(age<0)

        {

            while(pending.Count>0&&HatchCelebration.Celebrated(pending.Peek().id))pending.Dequeue();   // already shown by the big hatch celebration
            if(pending.Count==0||HatchCelebration.Active)return;if(owned==null)Build();   // waits for the big hatch celebrationcurrent=pending.Dequeue();ShownCount++;age=0;owned.SetActive(true);

            var theme=FinpalsUITheme.Current;Color accent=FishRarityStyle.Accent(current.rarity);

            PixelUI.SetBoxColors(box,theme.BackgroundPanel,accent);heading.color=accent;details.color=theme.TextPrimary;traits.color=theme.TextSecondary;ornament.color=accent;

            heading.text="NEW HATCH \u00b7 "+current.RarityLabel.ToUpperInvariant();details.text=current.name+" · "+current.species;traits.text=current.features;

            ornament.text="Tap your fish to meet them";

            for(int i=0;i<glints.Length;i++){glints[i].gameObject.SetActive(current.Strength>0&&Math.Abs(i-2)<current.Strength);glints[i].color=accent;}

        }

        age+=Time.unscaledDeltaTime;float hold=6+current.Strength;group.alpha=Mathf.Min(Mathf.Clamp01(age/.25f),Mathf.Clamp01((hold+.5f-age)/.5f));

        // Stronger tiers add a gentle ornament pulse, not a flashing screen or modal interruption.

        for(int i=0;i<glints.Length;i++){var c=glints[i].color;c.a=.65f+.35f*Mathf.Sin(age*(2+current.Strength)+i*.5f);glints[i].color=c;}

        if(age>=hold+.5f){owned.SetActive(false);current=null;age=-1;}

    }

}

