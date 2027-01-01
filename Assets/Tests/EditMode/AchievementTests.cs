using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Logros (issue #112): catálogo del cliente, textos ES/EN, iconos por código y parseo del servidor.
public class AchievementTests
{
    [TearDown]
    public void TearDown()
    {
        RunState.Clear();
        AchievementManager.Clear();
    }

    [Test]
    public void Catalog_HasTheSevenAchievementsWithTheirTargets()
    {
        var targets = new Dictionary<string, int>();
        foreach (var definition in AchievementManager.All)
        {
            Assert.IsFalse(targets.ContainsKey(definition.Id), $"id repetido: {definition.Id}");
            targets[definition.Id] = definition.Target;
        }

        Assert.AreEqual(7, targets.Count);
        Assert.AreEqual(1, targets["first-blood"]);
        Assert.AreEqual(5, targets["survivor"]);
        Assert.AreEqual(10, targets["veteran"]);
        Assert.AreEqual(100, targets["centurion"]);
        Assert.AreEqual(50, targets["collector"]);
        Assert.AreEqual(1, targets["companion"]);
        Assert.AreEqual(5000, targets["unstoppable"]);
    }

    [Test]
    public void Texts_NameAndDescriptionExistInSpanishAndEnglish()
    {
        foreach (var definition in AchievementManager.All)
        {
            foreach (string key in new[] { definition.NameKey, definition.DescriptionKey })
            {
                Assert.IsTrue(LocalizedTexts.TryGet(key, LanguageManager.Language.Spanish, out string es), key);
                Assert.IsTrue(LocalizedTexts.TryGet(key, LanguageManager.Language.English, out string en), key);
                Assert.IsNotEmpty(es, key);
                Assert.IsNotEmpty(en, key);
            }
        }
    }

    [Test]
    public void Texts_OrbitronioKeysUseOnlyLowercaseLettersAndSpaces()
    {
        // Orbitronio solo tiene a-z: ni mayúsculas, ni ñ, ni tildes, ni cifras ni signos.
        string[] keys =
        {
            "achievements.title", "achievements.unlocked", "achievements.loading",
            "achievements.error", "achievements.needLogin",
        };
        foreach (string key in keys)
        {
            foreach (var language in new[] { LanguageManager.Language.Spanish, LanguageManager.Language.English })
            {
                Assert.IsTrue(LocalizedTexts.TryGet(key, language, out string text), key);
                foreach (char c in text)
                    Assert.IsTrue(c == ' ' || (c >= 'a' && c <= 'z'), $"{key}: '{text}'");
            }
        }
    }

    [Test]
    public void Icons_AreDrawnForEveryAchievementLockedAndUnlocked()
    {
        foreach (var definition in AchievementManager.All)
        {
            foreach (bool unlocked in new[] { false, true })
            {
                var sprite = AchievementIcon.SpriteFor(definition, unlocked);
                Assert.IsNotNull(sprite, definition.Id);
                Assert.AreEqual(96, sprite.texture.width, definition.Id);

                int painted = 0;
                foreach (var pixel in sprite.texture.GetPixels())
                    if (pixel.a > 0.5f) painted++;
                Assert.Greater(painted, 1000, $"{definition.Id} desbloqueado={unlocked}");
            }
        }
    }

    [Test]
    public void Progress_IsCappedAtTheTarget()
    {
        Assert.AreEqual("0 / 5", AchievementManager.FormatProgress(0, 5));
        Assert.AreEqual("3 / 5", AchievementManager.FormatProgress(3, 5));
        Assert.AreEqual("5 / 5", AchievementManager.FormatProgress(9, 5));
        Assert.AreEqual("0 / 100", AchievementManager.FormatProgress(-2, 100));
    }

    [Test]
    public void ServerJson_ParsesAchievementsAndNewlyUnlocked()
    {
        var response = JsonUtility.FromJson<AchievementsResponse>(
            "{\"achievements\":[{\"id\":\"survivor\",\"progress\":5,\"target\":5,\"unlocked\":true," +
            "\"unlockedAt\":\"2027-01-01T12:00:00.0000000Z\"},{\"id\":\"veteran\",\"progress\":5," +
            "\"target\":10,\"unlocked\":false,\"unlockedAt\":null}],\"newlyUnlocked\":[\"survivor\"]}");

        Assert.AreEqual(2, response.achievements.Length);
        Assert.IsTrue(response.achievements[0].unlocked);
        Assert.AreEqual(5, response.achievements[0].progress);
        Assert.IsFalse(response.achievements[1].unlocked);
        Assert.AreEqual(new[] { "survivor" }, response.newlyUnlocked);

        var match = JsonUtility.FromJson<MatchResultResponse>(
            "{\"success\":true,\"diamondsEarned\":3,\"diamonds\":40,\"newlyUnlocked\":[\"first-blood\"]}");
        Assert.AreEqual(new[] { "first-blood" }, match.newlyUnlocked);
    }

    [Test]
    public void Cache_SeLimpiaAlCambiarDeCuenta()
    {
        var response = new AchievementsResponse
        {
            achievements = new[]
            {
                new AchievementStateDto { id = "survivor", progress = 5, target = 5, unlocked = true },
            },
        };
        AchievementManager.Use(response, userId: 7);
        Assert.IsTrue(AchievementManager.IsLoaded);
        Assert.IsTrue(AchievementManager.IsUnlocked("survivor"));

        // La misma cuenta (p. ej. al cambiar el nombre) conserva la caché.
        AchievementManager.OnSessionChanged(7);
        Assert.IsTrue(AchievementManager.IsUnlocked("survivor"));

        // Otra cuenta: nada de la anterior, ni siquiera mientras cargan los suyos.
        AchievementManager.OnSessionChanged(8);
        Assert.IsFalse(AchievementManager.IsLoaded);
        Assert.IsFalse(AchievementManager.IsUnlocked("survivor"));
        Assert.AreEqual("0 / 5",
            AchievementManager.ProgressText(AchievementManager.Find("survivor")));

        // Cerrar sesión también la limpia.
        AchievementManager.Use(response, userId: 8);
        AchievementManager.OnSessionChanged(0);
        Assert.IsFalse(AchievementManager.IsUnlocked("survivor"));
    }

    [Test]
    public void RunState_CountersStartAtZeroAndClearResetsThem()
    {
        RunState.EnemiesKilled = 12;
        RunState.CollectiblesCollected = 4;
        RunState.ElapsedSeconds = 95f;

        RunState.Clear();

        Assert.AreEqual(0, RunState.EnemiesKilled);
        Assert.AreEqual(0, RunState.CollectiblesCollected);
        Assert.AreEqual(0f, RunState.ElapsedSeconds);
    }
}
