using TMPro;
using UnityEngine;

// Fuente de las cifras (Roboto), guardada en Resources para tenerla desde que arranca el juego (issue #180).
public class NumberFontSettings : ScriptableObject
{
    public const string ResourcePath = "NumberFontSettings";

    [SerializeField] private TMP_FontAsset numberFont;

    public TMP_FontAsset NumberFont => numberFont;
    public bool HasFont => numberFont != null;
}
