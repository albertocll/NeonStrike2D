using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class SkinShopTests
{
    [TestCase("shop.title")]
    [TestCase("shop.buy")]
    [TestCase("shop.equip")]
    [TestCase("shop.equipped")]
    [TestCase("shop.loading")]
    [TestCase("shop.offline")]
    [TestCase("shop.error")]
    [TestCase("shop.notEnough")]
    [TestCase("shop.alreadyOwned")]
    [TestCase("shop.notFound")]
    [TestCase("skin.violet-1")]
    [TestCase("skin.violet-2")]
    [TestCase("skin.cyrus-1")]
    [TestCase("skin.cyrus-2")]
    [TestCase("skin.atlas-1")]
    [TestCase("skin.atlas-2")]
    [TestCase("skin.nyx-1")]
    [TestCase("skin.nyx-2")]
    public void Texts_ExistInBothLanguages(string key)
    {
        Assert.IsTrue(LocalizedTexts.TryGet(key, LanguageManager.Language.Spanish, out var spanish));
        Assert.IsTrue(LocalizedTexts.TryGet(key, LanguageManager.Language.English, out var english));
        Assert.IsNotEmpty(spanish);
        Assert.IsNotEmpty(english);
    }

    // Orbitronio solo dibuja bien a-z: ni mayúsculas, ni tildes, ni signos. {0} es el precio, en Roboto.
    [Test]
    public void Texts_OnlyUseLettersOrbitronioCanDraw()
    {
        foreach (string key in LocalizedTexts.Keys.Where(k => k.StartsWith("shop.") || k.StartsWith("skin.")))
            foreach (var language in new[] { LanguageManager.Language.Spanish, LanguageManager.Language.English })
            {
                LocalizedTexts.TryGet(key, language, out var text);
                StringAssert.IsMatch("^[a-z ]+$", text.Replace("{0}", ""), $"{key} ({language})");
            }
    }

    // Los códigos que puede devolver /shop/skins/unlock tienen que estar mapeados a un texto.
    [TestCase("SKIN_NOT_FOUND")]
    [TestCase("SKIN_ALREADY_OWNED")]
    [TestCase("NOT_ENOUGH_DIAMONDS")]
    public void ServerCodes_HaveText(string code)
    {
        Assert.IsTrue(LocalizedTexts.TryGetCodeKey(code, out var key));
        Assert.IsTrue(LocalizedTexts.TryGet(key, LanguageManager.Language.Spanish, out _));
    }

    [Test]
    public void ParsesCatalog_FromServerJson()
    {
        const string json = "{\"diamonds\":300,\"skins\":[" +
            "{\"id\":\"violet-1\",\"character\":\"violet\",\"price\":150,\"owned\":true}," +
            "{\"id\":\"atlas-2\",\"character\":\"atlas\",\"price\":400,\"owned\":false}]}";

        var response = JsonUtility.FromJson<ShopSkinsResponse>(json);

        Assert.AreEqual(300, response.diamonds);
        Assert.AreEqual(2, response.skins.Length);
        Assert.AreEqual("violet-1", response.skins[0].id);
        Assert.AreEqual("violet", response.skins[0].character);
        Assert.AreEqual(150, response.skins[0].price);
        Assert.IsTrue(response.skins[0].owned);
        Assert.IsFalse(response.skins[1].owned);
    }

    [Test]
    public void ParsesUnlock_Success()
    {
        var response = JsonUtility.FromJson<UnlockSkinResponse>(
            "{\"success\":true,\"skinId\":\"atlas-2\",\"diamonds\":100}");

        Assert.IsTrue(response.success);
        Assert.AreEqual("atlas-2", response.skinId);
        Assert.AreEqual(100, response.diamonds);
    }

    [Test]
    public void ParsesUnlock_Error()
    {
        var response = JsonUtility.FromJson<UnlockSkinResponse>(
            "{\"success\":false,\"message\":\"No tienes diamantes suficientes.\",\"code\":\"NOT_ENOUGH_DIAMONDS\"}");

        Assert.IsFalse(response.success);
        Assert.AreEqual("NOT_ENOUGH_DIAMONDS", response.code);
    }
}
