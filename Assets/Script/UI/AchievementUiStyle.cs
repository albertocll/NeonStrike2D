using TMPro;
using UnityEngine;

// Estilo común del panel y el aviso de logros (issue #112): paleta del juego y fuentes.
// Orbitronio solo para letras minúsculas (título, botón, aviso); nombres, descripciones y
// cifras en Roboto, que es la fuente de las cifras guardada en Resources (issue #180).
public static class AchievementUiStyle
{
    public static readonly Color Window = new Color(0.03f, 0.04f, 0.06f, 0.97f);
    public static readonly Color Dim = new Color(0f, 0f, 0f, 0.82f);
    public static readonly Color RowLocked = new Color(1f, 1f, 1f, 0.04f);
    public static readonly Color TextLocked = new Color(0.62f, 0.66f, 0.74f, 1f);
    public static readonly Color TextMuted = new Color(0.78f, 0.82f, 0.9f, 1f);

    private static TMP_FontAsset roboto;

    public static TMP_FontAsset Roboto
    {
        get
        {
            if (roboto == null)
            {
                var settings = Resources.Load<NumberFontSettings>(NumberFontSettings.ResourcePath);
                roboto = settings != null ? settings.NumberFont : null;
            }
            return roboto;
        }
    }

    // Etiqueta en Roboto creada desde cero, alineada a la izquierda y centrada en vertical.
    public static TMP_Text CreateRobotoLabel(Transform parent, string name, float fontSize, Color color,
        TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var label = go.AddComponent<TextMeshProUGUI>();
        if (Roboto != null) label.font = Roboto;
        label.fontSize = fontSize;
        label.color = color;
        label.alignment = alignment;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        return label;
    }

    public static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
