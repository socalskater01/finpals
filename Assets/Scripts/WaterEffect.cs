using UnityEngine;

// An AURA: a buyable effect that changes how the whole tank's water looks (Reef Glow, ...).
// Put this on the ROOT of each aura prefab (next to its look script, e.g. ReefGlowFX) and add
// the prefab to WaterEffectManager's catalog. Name, pictures and shell / pearl cost are in the
// "Shop" section of this component. Only one aura is on at a time; it fades in and out.
// The EFFECTS shop also sells LIGHTING moods (LightingMood) and BACKDROPS (Backdrop): each kind
// has its own slot, so one aura + one lighting mood + one backdrop can be on together.
public class WaterEffect : ShopItem
{
    public enum Kind { Aura, Lighting, Backdrop }

    [Header("Aura")]
    public Kind kind = Kind.Aura;
    [Min(0.01f)] public float fadeSeconds = 1.2f;
    // Rare and up show a coloured rarity label and card rim in the shop (same colours as fish).
    public FishRarity rarity = FishRarity.Normal;
    public override FishRarity ShopRarity => rarity;

    // 0..1: how much of the effect is showing (the manager fades it; 1 when dropped in to test)
    [System.NonSerialized] public float blend = 1f;
}
