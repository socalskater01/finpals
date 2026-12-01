using TMPro;
using UnityEngine;

// One preset supplies both TMP and the legacy Text bindings used by existing menus.
[CreateAssetMenu(menuName = "FINPALS/Text Preset")]
public sealed class FinpalsTextPreset : ScriptableObject
{
    public Font legacyFont;
    public TMP_FontAsset tmpFont;
    public int size = 10;
    public bool bold;
}
