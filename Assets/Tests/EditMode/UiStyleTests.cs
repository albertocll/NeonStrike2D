using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

public class UiStyleTests
{
    [Test]
    public void Palette_MatchesExistingGameColors()
    {
        Assert.AreEqual("00E5FF", ColorUtility.ToHtmlStringRGB(UiStyle.Cyan));
        Assert.AreEqual("C850C0", ColorUtility.ToHtmlStringRGB(UiStyle.Magenta));
        Assert.AreEqual("7B2FFF", ColorUtility.ToHtmlStringRGB(UiStyle.Morado));
    }

    [Test]
    public void Sizes_MatchMeasuredMenuButtons()
    {
        Assert.AreEqual(new Vector2(250f, 90f), UiStyle.BotonPrincipal);
        Assert.AreEqual(new Vector2(250f, 68f), UiStyle.BotonSecundario);
        Assert.AreEqual(new Vector2(72f, 72f), UiStyle.BotonCerrar);
        Assert.Greater(UiStyle.BotonPrincipal.y, UiStyle.BotonSecundario.y);
    }

    [Test]
    public void Variants_HaveDistinctLabelColors()
    {
        Assert.AreNotEqual(UiStyle.LabelColor(UiButtonVariant.Principal),
            UiStyle.LabelColor(UiButtonVariant.Secundario));
        Assert.AreNotEqual(UiStyle.LabelColor(UiButtonVariant.Peligro),
            UiStyle.LabelColor(UiButtonVariant.Principal));
        Assert.AreNotEqual(UiStyle.LabelColor(UiButtonVariant.Cerrar),
            UiStyle.LabelColor(UiButtonVariant.Secundario));
    }

    [Test]
    public void Apply_SetsLabelAndColorBlock_WithoutTouchingSize()
    {
        var go = new GameObject("Boton", typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = (RectTransform)go.transform;
        rect.sizeDelta = UiStyle.BotonDialogo;

        UiStyle.Apply(go.GetComponent<Button>(), UiButtonVariant.Peligro);

        Assert.AreEqual(UiStyle.RojoPeligro, UiStyle.LabelColor(UiButtonVariant.Peligro));
        Assert.AreEqual(UiStyle.Colors(UiButtonVariant.Peligro).pressedColor,
            go.GetComponent<Button>().colors.pressedColor);
        Assert.AreEqual(UiStyle.BotonDialogo, rect.sizeDelta);
        Object.DestroyImmediate(go);
    }

    [Test]
    public void Apply_WithoutLabelOrButton_DoesNotThrow()
    {
        var go = new GameObject("Cerrar", typeof(RectTransform), typeof(Image), typeof(Button));
        Assert.DoesNotThrow(() => UiStyle.Apply(go.GetComponent<Button>(), UiButtonVariant.Cerrar));
        Assert.DoesNotThrow(() => UiStyle.Apply(null, UiButtonVariant.Principal));
        Object.DestroyImmediate(go);
    }

    [Test]
    public void Spacing_IsPositiveAndOrdered()
    {
        Assert.Greater(UiStyle.MargenVentana, 0f);
        Assert.Greater(UiStyle.EspaciadoFilaBotones, UiStyle.EspaciadoColumna);
        Assert.Greater(UiStyle.EspaciadoColumna, UiStyle.EspaciadoRejilla);
    }
}
