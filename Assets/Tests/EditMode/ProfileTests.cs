using System.Linq;
using NUnit.Framework;
using UnityEngine;

// Perfil editable (issue #110): textos, catálogo de avatares y respuestas del servidor.
public class ProfileTests
{
    [TestCase("menu.profile")]
    [TestCase("profile.title")]
    [TestCase("profile.stats")]
    [TestCase("profile.save")]
    [TestCase("profile.loading")]
    [TestCase("profile.saved")]
    [TestCase("profile.error")]
    [TestCase("profile.invalidAvatar")]
    public void Texts_ExistInBothLanguages(string key)
    {
        Assert.IsTrue(LocalizedTexts.TryGet(key, LanguageManager.Language.Spanish, out var spanish));
        Assert.IsTrue(LocalizedTexts.TryGet(key, LanguageManager.Language.English, out var english));
        Assert.IsNotEmpty(spanish);
        Assert.IsNotEmpty(english);
    }

    // Orbitronio solo dibuja bien a-z: ni mayúsculas, ni tildes, ni signos. {0} y {1} son cifras, en Roboto.
    [Test]
    public void OrbitronioTexts_OnlyUseLettersOrbitronioCanDraw()
    {
        foreach (string key in LocalizedTexts.Keys.Where(k =>
                     k == "menu.profile" || k.StartsWith("avatar.") ||
                     k == "profile.title" || k == "profile.stats" || k == "profile.save"))
            foreach (var language in new[] { LanguageManager.Language.Spanish, LanguageManager.Language.English })
            {
                LocalizedTexts.TryGet(key, language, out var text);
                StringAssert.IsMatch("^[a-z ]+$",
                    text.Replace("{0}", "").Replace("{1}", ""), $"{key} ({language})");
            }
    }

    [Test]
    public void Catalog_HasEightUniqueAvatarsWithTextAndSprite()
    {
        Assert.AreEqual(8, AvatarCatalog.Ids.Length);
        Assert.AreEqual(8, AvatarCatalog.Ids.Distinct().Count());
        Assert.IsTrue(AvatarCatalog.IsValid(AvatarCatalog.Default));
        foreach (string avatarId in AvatarCatalog.Ids)
        {
            Assert.IsTrue(AvatarCatalog.IsValid(avatarId), avatarId);
            Assert.IsTrue(LocalizedTexts.TryGet($"avatar.{avatarId}", LanguageManager.Language.Spanish, out _), avatarId);
            Assert.IsTrue(LocalizedTexts.TryGet($"avatar.{avatarId}", LanguageManager.Language.English, out _), avatarId);
            Assert.IsNotNull(AvatarCatalog.SpriteOf(AvatarCatalog.CharacterOf(avatarId)), avatarId);
        }
    }

    [Test]
    public void Catalog_UnknownIdFallsBackToDefault()
    {
        Assert.IsFalse(AvatarCatalog.IsValid("inventado"));
        Assert.IsFalse(AvatarCatalog.IsValid(null));
        Assert.AreEqual("violet", AvatarCatalog.CharacterOf("inventado"));
        Assert.IsFalse(AvatarCatalog.IsVariantB("inventado"));
        Assert.AreEqual("nyx", AvatarCatalog.CharacterOf("nyx-b"));
        Assert.IsTrue(AvatarCatalog.IsVariantB("nyx-b"));
        Assert.IsFalse(AvatarCatalog.IsVariantB("nyx-a"));
    }

    [Test]
    public void ParsesProfile_FromServerJson()
    {
        var profile = JsonUtility.FromJson<ProfileResponse>(
            "{\"success\":true,\"message\":\"Perfil guardado.\",\"username\":\"Piloto\",\"avatarId\":\"atlas-b\",\"bestWave\":7,\"bestScore\":9999,\"token\":\"abc\"}");
        Assert.IsTrue(profile.success);
        Assert.AreEqual("Piloto", profile.username);
        Assert.AreEqual("atlas-b", profile.avatarId);
        Assert.AreEqual(7, profile.bestWave);
        Assert.AreEqual(9999, profile.bestScore);
    }

    [Test]
    public void ParsesRankingAndFriends_WithAvatar()
    {
        var ranking = JsonUtility.FromJson<RankingList>(
            "{\"items\":[{\"userId\":1,\"username\":\"Piloto\",\"avatarId\":\"cyrus-a\",\"bestWave\":3,\"score\":500}]}");
        Assert.AreEqual("cyrus-a", ranking.items[0].avatarId);

        var friends = JsonUtility.FromJson<FriendsResponse>(
            "{\"items\":[{\"username\":\"Amigo\",\"avatarId\":\"nyx-a\",\"online\":true}]}");
        Assert.AreEqual("nyx-a", friends.items[0].avatarId);
        Assert.IsTrue(friends.items[0].online);
    }

    [Test]
    public void InvalidAvatarCode_HasText()
    {
        Assert.IsTrue(LocalizedTexts.TryGetCodeKey("INVALID_AVATAR", out var key));
        Assert.IsTrue(LocalizedTexts.TryGet(key, LanguageManager.Language.Spanish, out _));
        Assert.IsTrue(LocalizedTexts.TryGet(key, LanguageManager.Language.English, out _));
    }
}
