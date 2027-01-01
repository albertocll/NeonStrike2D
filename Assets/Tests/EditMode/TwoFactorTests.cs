using System.Text.RegularExpressions;
using NUnit.Framework;

// Verificación en dos pasos (issue #200): validación del código en el panel de login, errores
// del backend y textos en los dos idiomas.
public class TwoFactorTests
{
    [Test]
    public void CodigoValido_NoDaError()
    {
        Assert.IsNull(TwoFactorUI.ValidateCode("042137"));
    }

    [Test]
    public void CodigoVacio_PideRellenarlo()
    {
        Assert.AreEqual("msg.fillFields", TwoFactorUI.ValidateCode(""));
        Assert.AreEqual("msg.fillFields", TwoFactorUI.ValidateCode(null));
    }

    [TestCase("12345")]
    [TestCase("1234567")]
    [TestCase("12a456")]
    [TestCase("12 456")]
    public void CodigoMalFormado_Avisa(string code)
    {
        Assert.AreEqual("reset.codeRule", TwoFactorUI.ValidateCode(code));
    }

    [TestCase("TWO_FACTOR_REQUIRED", "twoFactor.sent")]
    [TestCase("TWO_FACTOR_NO_PASSWORD", "twoFactor.noPassword")]
    [TestCase("INVALID_CODE", "server.invalidCode")]
    [TestCase("CODE_EXPIRED", "server.codeExpired")]
    [TestCase("CODE_USED", "server.codeUsed")]
    [TestCase("TOO_MANY_ATTEMPTS", "server.tooManyAttempts")]
    [TestCase("BAD_CREDENTIALS", "server.badCredentials")]
    public void ErroresDelBackend_SeTraducenPorSuCodigo(string code, string key)
    {
        Assert.AreEqual(LanguageManager.Get(key), LanguageManager.ServerError(code, "texto cualquiera", "twoFactor.error"));
    }

    [Test]
    public void TextosNuevos_EnLosDosIdiomas()
    {
        string[] keys =
        {
            "options.twoFactor", "twoFactor.title", "twoFactor.confirm", "twoFactor.enable",
            "twoFactor.disable", "twoFactor.sent", "twoFactor.verifying", "twoFactor.error",
            "twoFactor.settings", "twoFactor.on", "twoFactor.off", "twoFactor.noPassword"
        };
        foreach (var key in keys)
        {
            Assert.IsTrue(LocalizedTexts.TryGet(key, LanguageManager.Language.Spanish, out var es) && !string.IsNullOrEmpty(es), key);
            Assert.IsTrue(LocalizedTexts.TryGet(key, LanguageManager.Language.English, out var en) && !string.IsNullOrEmpty(en), key);
        }
    }

    // Textos en Orbitronio: minúsculas, sin puntuación y sin ñ ni tildes.
    [Test]
    public void TextosEnOrbitronio_SinMayusculasNiPuntuacionNiEnie()
    {
        var allowed = new Regex("^[a-z0-9 ]+$");
        foreach (var key in new[] { "options.twoFactor", "twoFactor.title", "twoFactor.confirm", "twoFactor.enable", "twoFactor.disable" })
        {
            LocalizedTexts.TryGet(key, LanguageManager.Language.Spanish, out var es);
            LocalizedTexts.TryGet(key, LanguageManager.Language.English, out var en);
            StringAssert.IsMatch(allowed.ToString(), es, key);
            StringAssert.IsMatch(allowed.ToString(), en, key);
        }
    }
}
