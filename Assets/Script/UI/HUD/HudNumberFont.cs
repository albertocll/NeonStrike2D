using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

// Cifras en Roboto dentro de textos en Orbitronio (issue #344).
// En Orbitronio el 1 lleva una raya encima y los signos (punto, guion, almohadilla...) son dibujos
// de planetas, así que esa fuente se usa solo para letras minúsculas. Los números van con la
// etiqueta <font="cifras">, que se resuelve a Roboto en cualquier escena.
// Antes que los LocalizedText de la escena, que ya necesitan la fuente al activarse.
[DefaultExecutionOrder(-100)]
public class HudNumberFont : MonoBehaviour
{
    public const string Alias = "cifras";

    [SerializeField] private TMP_FontAsset numberFont;

    private static TMP_FontAsset font;

    // Antes de la primera escena: el menú y la selección de personaje no llevan este componente y
    // pintaban las cifras en Orbitronio (issue #180).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void LoadFont()
    {
        var settings = Resources.Load<NumberFontSettings>(NumberFontSettings.ResourcePath);
        Use(settings != null ? settings.NumberFont : null);
    }

    private void Awake() => Use(numberFont);

    // Se queda puesta al cambiar de escena: la transición entre niveles también tiene cifras.
    private static void Use(TMP_FontAsset asset)
    {
        if (asset != null) font = asset;
        TMP_Text.OnFontAssetRequest -= Resolve;
        TMP_Text.OnFontAssetRequest += Resolve;
    }

    private static TMP_FontAsset Resolve(int hashCode, string name) =>
        name == Alias ? font : null;

    // Número envuelto para que salga en Roboto. Sin ninguna escena que cargue la fuente, número normal.
    public static string Wrap(int value) => WrapDigits(value.ToString());

    // Lo mismo con todas las cifras de una frase.
    public static string WrapDigits(string text) => Wrap(text, @"\d+");

    // Lo mismo con el texto entero: precios, con su coma y el símbolo de la moneda.
    public static string WrapAll(string text) => Wrap(text, @".+");

    private static string Wrap(string text, string pattern) =>
        font == null || string.IsNullOrEmpty(text)
            ? text
            : Regex.Replace(text, pattern, $"<font=\"{Alias}\"><size=85%><voffset=-0.33em>$0</voffset></size></font>");

    public static bool IsOrbitronio(TMP_Text text) =>
        text != null && text.font != null && text.font.name.Contains("Orbitronio");
}
