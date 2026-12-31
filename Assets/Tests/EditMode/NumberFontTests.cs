using NUnit.Framework;
using UnityEngine;

public class NumberFontTests
{
    // Sin esta fuente, el menú y la selección de personaje pintan el 1 con una raya encima (issue #180).
    [Test]
    public void NumberFont_IsAvailableFromResources()
    {
        var settings = Resources.Load<NumberFontSettings>(NumberFontSettings.ResourcePath);

        Assert.IsTrue(settings != null);
        Assert.IsTrue(settings.HasFont);
    }
}
