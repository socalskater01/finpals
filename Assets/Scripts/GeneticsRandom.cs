using System;
using UnityEngine;

[Serializable]
public sealed class GeneticsRandomSave
{
    public int version=1;
    public long state, births;
}

// Explicit xorshift32 stream; never consumes Unity's gameplay RNG. Algorithm is versioned by save.
public struct GeneticsRandom
{
    public uint State {get;private set;}
    public GeneticsRandom(uint seed) { State=seed==0?0x6D2B79F5u:seed; }
    public int Next(int exclusiveMax)
    {
        if(exclusiveMax<=0)throw new ArgumentOutOfRangeException(nameof(exclusiveMax));
        if(State==0)State=0x6D2B79F5u;
        uint bound=(uint)exclusiveMax,limit=uint.MaxValue-(uint.MaxValue%bound),x;
        do { x=State;x^=x<<13;x^=x>>17;x^=x<<5;State=x; } while(x>limit);
        // xorshift produces 1..uint.MaxValue, so map that interval without modulo bias.
        return (int)((x-1)%bound);
    }
}

public static class FishBreedingGenetics
{
    static bool initialized;
    static GeneticsRandom rng;
    static long births;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ResetSession() { initialized=false; births=0; rng=default; }
    static void Ensure()
    {
        if(initialized)return;
        var saved=TankSave.Load();var state=saved?.geneticsRandom;
        // JsonUtility can materialize an empty nested object for absent legacy fields.
        if(state!=null && state.version==0 && state.state==0)state=null;
        if(state!=null && state.version!=1)throw new InvalidOperationException("Unsupported genetics RNG version; refusing to overwrite it");
        uint seed=0;
        if(state!=null&&state.state>0&&state.state<=uint.MaxValue) {seed=(uint)state.state;births=Math.Max(0,state.births);}
        else
        {
            // Stable legacy migration; a new empty tank gets a fresh seed without consuming gameplay RNG.
            string source=saved!=null?JsonUtility.ToJson(saved):Guid.NewGuid().ToString("N");
            seed=2166136261;
            unchecked {foreach(char c in source)seed=(seed^c)*16777619;}
        }
        rng=new GeneticsRandom(seed);initialized=true;
    }
    public static GeneticsRandomSave Capture() {Ensure();return new GeneticsRandomSave {state=rng.State,births=births};}
    public static FishGenome Newborn(FishGenome mother,FishGenome father)
    {
        Ensure();var next=rng;var genome=FishGenetics.Breed(mother,father,ref next);
        rng=next;births++;return genome;
    }
}
