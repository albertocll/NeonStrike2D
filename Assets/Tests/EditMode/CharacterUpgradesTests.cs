using System.Linq;
using NUnit.Framework;
using UnityEngine;

// Mejoras de stats con diamantes (issue #202).
public class CharacterUpgradesTests
{
    [TestCase("upgrades.title")]
    [TestCase("upgrades.open")]
    [TestCase("upgrades.health")]
    [TestCase("upgrades.speed")]
    [TestCase("upgrades.damage")]
    [TestCase("upgrades.level")]
    [TestCase("upgrades.max")]
    [TestCase("upgrades.needLogin")]
    [TestCase("upgrades.loading")]
    [TestCase("upgrades.offline")]
    [TestCase("upgrades.error")]
    [TestCase("upgrades.maxed")]
    [TestCase("upgrades.notFound")]
    [TestCase("upgrades.outdated")]
    public void Texts_ExistInBothLanguages(string key)
    {
        Assert.IsTrue(LocalizedTexts.TryGet(key, LanguageManager.Language.Spanish, out var spanish));
        Assert.IsTrue(LocalizedTexts.TryGet(key, LanguageManager.Language.English, out var english));
        Assert.IsNotEmpty(spanish);
        Assert.IsNotEmpty(english);
    }

    // Orbitronio solo dibuja bien a-z: ni mayúsculas, ni tildes, ni signos. Las cifras van en Roboto.
    [Test]
    public void Texts_OnlyUseLettersOrbitronioCanDraw()
    {
        foreach (string key in LocalizedTexts.Keys.Where(k => k.StartsWith("upgrades.")))
            foreach (var language in new[] { LanguageManager.Language.Spanish, LanguageManager.Language.English })
            {
                LocalizedTexts.TryGet(key, language, out var text);
                StringAssert.IsMatch("^[a-z ]+$",
                    text.Replace("{0}", "").Replace("{1}", ""), $"{key} ({language})");
            }
    }

    // Los códigos que puede devolver /shop/upgrades/buy tienen que estar mapeados a un texto.
    [TestCase("CHARACTER_NOT_FOUND")]
    [TestCase("UPGRADE_NOT_FOUND")]
    [TestCase("UPGRADE_MAXED")]
    [TestCase("UPGRADE_OUTDATED")]
    [TestCase("NOT_ENOUGH_DIAMONDS")]
    public void ServerCodes_HaveText(string code)
    {
        Assert.IsTrue(LocalizedTexts.TryGetCodeKey(code, out var key));
        Assert.IsTrue(LocalizedTexts.TryGet(key, LanguageManager.Language.Spanish, out _));
    }

    [Test]
    public void ParsesCatalog_FromServerJson()
    {
        const string json = "{\"diamonds\":425,\"upgrades\":[" +
            "{\"character\":\"violet\",\"stat\":\"health\",\"level\":1,\"maxLevel\":5,\"percentPerLevel\":4,\"nextCost\":125}," +
            "{\"character\":\"nyx\",\"stat\":\"damage\",\"level\":5,\"maxLevel\":5,\"percentPerLevel\":5,\"nextCost\":0}]}";

        var response = JsonUtility.FromJson<UpgradesResponse>(json);

        Assert.AreEqual(425, response.diamonds);
        Assert.AreEqual(2, response.upgrades.Length);
        Assert.AreEqual("violet", response.upgrades[0].character);
        Assert.AreEqual(1, response.upgrades[0].level);
        Assert.AreEqual(125, response.upgrades[0].nextCost);
        Assert.AreEqual(0, response.upgrades[1].nextCost);
    }

    private static UpgradesResponse Catalog() => new()
    {
        diamonds = 100,
        upgrades = new[]
        {
            new UpgradeDto { character = "violet", stat = "health", level = 5, maxLevel = 5, percentPerLevel = 4, nextCost = 0 },
            new UpgradeDto { character = "violet", stat = "speed", level = 2, maxLevel = 5, percentPerLevel = 2, nextCost = 200 },
            new UpgradeDto { character = "violet", stat = "damage", level = 1, maxLevel = 5, percentPerLevel = 5, nextCost = 125 },
        }
    };

    [TearDown]
    public void ClearCatalog() => CharacterUpgrades.Clear();

    [Test]
    public void AppliesUpgrades_OnTopOfBaseStats()
    {
        CharacterUpgrades.Use(Catalog());

        Assert.AreEqual(120, CharacterUpgrades.UpgradedHealth("Violet", 100)); // +4 % x 5
        Assert.AreEqual(8.32f, CharacterUpgrades.UpgradedSpeed("Violet", 8f), 0.001f); // +2 % x 2
        Assert.AreEqual(1.05f, CharacterUpgrades.DamageMultiplier("Violet"), 0.001f);
    }

    [Test]
    public void WithoutCatalogOrCharacter_BaseStats()
    {
        CharacterUpgrades.Clear();
        Assert.AreEqual(100, CharacterUpgrades.UpgradedHealth("Violet", 100));
        Assert.AreEqual(8f, CharacterUpgrades.UpgradedSpeed("Violet", 8f));
        Assert.AreEqual(1f, CharacterUpgrades.DamageMultiplier("Violet"));

        CharacterUpgrades.Use(Catalog());
        Assert.AreEqual(100, CharacterUpgrades.UpgradedHealth("Atlas", 100));
        Assert.AreEqual(1f, CharacterUpgrades.DamageMultiplier("Atlas"));
    }

    [Test]
    public void Multiplier_NeverPassesTheCap()
    {
        Assert.AreEqual(1f, CharacterUpgrades.Multiplier(0, 4, 5));
        Assert.AreEqual(1.2f, CharacterUpgrades.Multiplier(5, 4, 5), 0.001f);
        Assert.AreEqual(1.2f, CharacterUpgrades.Multiplier(99, 4, 5), 0.001f);
        Assert.AreEqual(1f, CharacterUpgrades.Multiplier(-1, 4, 5));
    }

    // +25 % de daño: una de cada cuatro balas hace +1, el resto como siempre.
    [Test]
    public void DamageAccumulator_TurnsPercentIntoWholeBullets()
    {
        var accumulator = new DamageAccumulator();
        int extra = 0;
        for (int i = 0; i < 4; i++) extra += accumulator.ExtraFor(1, 1.25f);
        Assert.AreEqual(1, extra);

        extra = 0;
        for (int i = 0; i < 16; i++) extra += accumulator.ExtraFor(1, 1.25f);
        Assert.AreEqual(4, extra);
    }

    [Test]
    public void DamageAccumulator_WithoutUpgrade_NeverAdds()
    {
        var accumulator = new DamageAccumulator();
        for (int i = 0; i < 100; i++)
            Assert.AreEqual(0, accumulator.ExtraFor(1, 1f));
    }

    // +5 % de daño: la bala número 20 es la que suma el +1.
    [Test]
    public void DamageAccumulator_SmallPercent_Accumulates()
    {
        var accumulator = new DamageAccumulator();
        int extra = 0;
        for (int i = 0; i < 20; i++) extra += accumulator.ExtraFor(1, 1.05f);
        Assert.AreEqual(1, extra);
    }
}
