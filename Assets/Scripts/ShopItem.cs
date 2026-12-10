using UnityEngine;

// Everything the Upgrades shop needs to show and sell an item. Every buyable prefab has one
// of these on its ROOT (a Decoration prop or a WaterEffect aura) — select the prefab in the
// Project window and set its name, description, pictures and shell / pearl cost right here.
public abstract class ShopItem : MonoBehaviour
{
    [Header("Shop")]
    public string id = "item";                   // unique; used to save ownership & settings
    public string displayName = "Item";
    [TextArea(2, 4)] public string description = "";
    public Sprite icon;                          // small shop icon (falls back to the main sprite)
    public Sprite shopArt;                       // big picture in the unlock window (falls back to the icon)
    [Min(0)] public int shellCost = 200;
    [Min(0)] public int pearlCost = 1;
    [Tooltip("Only OLIVE the octopus shopkeeper sells it (not listed in the Upgrades shop until you own it).")]
    public bool soldByOlive;

    // Rare and up get a coloured rarity label and card rim in the shop (auras, fish cosmetics...).
    public virtual FishRarity ShopRarity => FishRarity.Normal;

    public virtual Sprite ShopIcon
    {
        get
        {
            if (icon != null) return icon;
            var sr = GetComponentInChildren<SpriteRenderer>();
            return sr != null ? sr.sprite : null;
        }
    }
}
