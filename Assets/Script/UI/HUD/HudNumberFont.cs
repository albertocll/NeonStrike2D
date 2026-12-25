using TMPro;
using UnityEngine;

// Cifras del HUD en Roboto dentro de textos en Orbitronio (issue #344).
// Las etiquetas (Vida, Puntos, Oleada) van en Orbitronio y los números con
// la etiqueta <font="cifras">, que este componente resuelve a Roboto.
public class HudNumberFont : MonoBehaviour
{
    public const string Alias = "cifras";

    [SerializeField] private TMP_FontAsset numberFont;

    private static TMP_FontAsset font;

    private void Awake()
    {
        font = numberFont;
        TMP_Text.OnFontAssetRequest -= Resolve;
        TMP_Text.OnFontAssetRequest += Resolve;
    }

    private void OnDestroy()
    {
        TMP_Text.OnFontAssetRequest -= Resolve;
        font = null;
    }

    private static TMP_FontAsset Resolve(int hashCode, string name) =>
        name == Alias ? font : null;

    // Número envuelto para que salga en Roboto. Sin el componente en la escena, número normal.
    public static string Wrap(int value) =>
        font != null ? $"<font=\"{Alias}\"><size=85%><voffset=-0.12em>{value}</voffset></size></font>" : value.ToString();
}
