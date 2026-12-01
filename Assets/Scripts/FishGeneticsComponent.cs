using UnityEngine;

[DisallowMultipleComponent]
public sealed class FishGeneticsComponent : MonoBehaviour
{
    [SerializeField] FishGenome genome;
    public FishGenome Export() => genome?.Copy();
    // Allocation-free visual observation; does not expose mutable saved alleles.
    public bool TryGetVisual(out FishVisualGenes visual)
    {
        visual=default;
        if(genome==null||!genome.IsValid)return false;
        visual=genome.Visual;return true;
    }
    public void Restore(FishGenome value)
    {
        // Preserve opaque future versions; generation refuses unsupported parents rather than discarding genes.
        genome=value==null || (value.version<=1 && string.IsNullOrEmpty(value.baseSpecies)) ? Founder(this) : value.Copy();
    }
    static FishGenome Founder(Component fish)
    {
        var rc=fish.GetComponent<FishRecolor>();
        return FishGenetics.Founder(FishSpecies.IdOf(fish),rc!=null?rc.hueShift:0);
    }
    public static FishGeneticsComponent Ensure(Component fish)
    {
        var component=fish.GetComponent<FishGeneticsComponent>()??fish.gameObject.AddComponent<FishGeneticsComponent>();
        if(component.genome==null || (component.genome.version<=1 && string.IsNullOrEmpty(component.genome.baseSpecies)))component.genome=Founder(fish);
        return component;
    }
}
