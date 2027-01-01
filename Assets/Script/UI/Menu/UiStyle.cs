using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Guía de estilo de la UI (issue #331): paleta, tamaños y variantes de botón en un solo sitio.
// Los valores salen de lo que ya usa el juego (escena MainMenu y botones creados por código),
// no de una paleta nueva: ver docs/guia-estilo-ui.md para la tabla medida.
// Aplicar una variante solo cambia colores (etiqueta y bloque de color del botón): no toca
// tamaño, posición, sprite ni layout, así que es seguro sobre botones clonados por código.
public enum UiButtonVariant
{
    Principal,
    Secundario,
    Peligro,
    Cerrar,
}

public static class UiStyle
{
    // Paleta existente (ButtonGlitchEffect, RankingRow, SkinSlot, DeleteAccountButton).
    public static readonly Color Cyan = new Color(0f, 0.898f, 1f, 1f);          // #00e5ff
    public static readonly Color Magenta = new Color(0.784f, 0.314f, 0.753f, 1f); // #c850c0
    public static readonly Color Morado = new Color(0.482f, 0.184f, 1f, 1f);     // #7b2fff
    public static readonly Color RojoPeligro = new Color(1f, 0.35f, 0.35f, 1f);  // título de borrar cuenta
    public static readonly Color HoverSecundario = new Color(0.6f, 0.9f, 1f, 1f); // MenuSecondaryButtonEffect
    public static readonly Color TextoClaro = new Color(0.86f, 0.9f, 1f, 1f);     // RankingRow
    public static readonly Color FondoVentana = new Color(0.03f, 0.04f, 0.06f, 1f);

    // Tamaños medidos en MainMenu (resolución de referencia 1920x1080) y en código.
    public static readonly Vector2 BotonPrincipal = new Vector2(250f, 90f);       // ButtonPlay
    public static readonly Vector2 BotonPrincipalAncho = new Vector2(480f, 84f);  // ButtonLogin/ButtonRegister
    public static readonly Vector2 BotonSecundario = new Vector2(250f, 68f);      // ButtonOptions/Exit/About
    public static readonly Vector2 BotonDialogo = new Vector2(240f, 56f);         // diálogo de borrar cuenta
    public static readonly Vector2 BotonCuenta = new Vector2(300f, 56f);          // OptionsMenu.AccountButtonSize
    public static readonly Vector2 BotonCerrar = new Vector2(72f, 72f);           // ButtonClose (la equis)
    public static readonly Vector2 BotonVolver = new Vector2(200f, 50f);          // BackButton

    // Fuentes de botón: la escena usa sobre todo 32/34; cuenta y diálogo, 28.
    public const float FuenteBoton = 32f;
    public const float FuenteBotonPequeno = 28f;
    public const float FuenteTituloVentana = 48f;

    // Espaciados y márgenes que ya usan las ventanas creadas por código.
    public const float MargenVentana = 40f;      // padding del diálogo de borrar cuenta
    public const float EspaciadoColumna = 24f;   // columna de ese diálogo
    public const float EspaciadoFilaBotones = 40f;
    public const float EspaciadoRejilla = 20f;   // rejilla de la tienda de skins

    // Color de la etiqueta de cada variante: es lo que distingue un botón de otro sin
    // cambiar su fondo, que sigue siendo el sprite de la plantilla.
    public static Color LabelColor(UiButtonVariant variant) => variant switch
    {
        UiButtonVariant.Principal => Cyan,
        UiButtonVariant.Peligro => RojoPeligro,
        UiButtonVariant.Cerrar => Magenta,
        _ => Color.white,
    };

    // Bloque de color del botón (tiñe el gráfico destino al pasar/pulsar). El secundario
    // conserva el bloque por defecto de Unity que ya traen los botones de la escena.
    public static ColorBlock Colors(UiButtonVariant variant)
    {
        var block = ColorBlock.defaultColorBlock;
        switch (variant)
        {
            case UiButtonVariant.Principal:
                block.highlightedColor = HoverSecundario;
                block.pressedColor = Cyan;
                block.selectedColor = HoverSecundario;
                break;
            case UiButtonVariant.Peligro:
                block.normalColor = new Color(1f, 0.85f, 0.85f, 1f);
                block.highlightedColor = new Color(1f, 0.6f, 0.6f, 1f);
                block.pressedColor = new Color(0.85f, 0.4f, 0.4f, 1f);
                block.selectedColor = new Color(1f, 0.6f, 0.6f, 1f);
                break;
            case UiButtonVariant.Cerrar:
                block.highlightedColor = new Color(1f, 0.8f, 1f, 1f);
                block.pressedColor = Magenta;
                block.selectedColor = new Color(1f, 0.8f, 1f, 1f);
                break;
        }
        return block;
    }

    // Aplica la variante a un botón ya creado. Sin botón no hace nada; sin etiqueta
    // (la equis de cerrar) solo pone el bloque de color.
    public static void Apply(Button button, UiButtonVariant variant)
    {
        if (button == null) return;
        button.colors = Colors(variant);
        var label = button.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.color = LabelColor(variant);
    }
}
