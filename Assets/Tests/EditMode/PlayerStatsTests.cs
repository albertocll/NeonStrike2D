using System.Linq;
using NUnit.Framework;
using UnityEngine;

// Estadísticas del jugador (issue #111): textos, formato de tiempo, respuesta del servidor y
// contadores de la partida.
public class PlayerStatsTests
{
    [TearDown]
    public void TearDown() => RunState.Clear();

    [TestCase("stats.open")]
    [TestCase("stats.title")]
    [TestCase("stats.games")]
    [TestCase("stats.enemies")]
    [TestCase("stats.bestWave")]
    [TestCase("stats.bestScore")]
    [TestCase("stats.playTime")]
    [TestCase("stats.collectibles")]
    [TestCase("stats.error")]
    public void Texts_ExistInBothLanguages(string key)
    {
        Assert.IsTrue(LocalizedTexts.TryGet(key, LanguageManager.Language.Spanish, out var spanish));
        Assert.IsTrue(LocalizedTexts.TryGet(key, LanguageManager.Language.English, out var english));
        Assert.IsNotEmpty(spanish);
        Assert.IsNotEmpty(english);
    }

    // Orbitronio solo dibuja bien a-z: ni mayúsculas, ni tildes, ni signos.
    [Test]
    public void Texts_OnlyUseLettersOrbitronioCanDraw()
    {
        foreach (string key in LocalizedTexts.Keys.Where(k => k.StartsWith("stats.")))
            foreach (var language in new[] { LanguageManager.Language.Spanish, LanguageManager.Language.English })
            {
                LocalizedTexts.TryGet(key, language, out var text);
                StringAssert.IsMatch("^[a-z ]+$", text, $"{key} ({language})");
            }
    }

    [TestCase(0, "00:00")]
    [TestCase(59, "00:00")]
    [TestCase(60, "00:01")]
    [TestCase(3661, "01:01")]
    [TestCase(360000, "100:00")]
    [TestCase(-5, "00:00")]
    public void FormatPlayTime_HoursAndMinutes(int seconds, string expected) =>
        Assert.AreEqual(expected, StatsUI.FormatPlayTime(seconds));

    [Test]
    public void ParsesStats_FromServerJson()
    {
        var stats = JsonUtility.FromJson<PlayerStatsResponse>(
            "{\"gamesPlayed\":2,\"enemiesKilled\":25,\"bestWave\":5,\"bestScore\":900," +
            "\"playTimeSeconds\":720,\"collectiblesCollected\":50}");

        Assert.AreEqual(2, stats.gamesPlayed);
        Assert.AreEqual(25, stats.enemiesKilled);
        Assert.AreEqual(5, stats.bestWave);
        Assert.AreEqual(900, stats.bestScore);
        Assert.AreEqual(720, stats.playTimeSeconds);
        Assert.AreEqual(50, stats.collectiblesCollected);
    }

    [Test]
    public void RunState_CountsKillsCollectiblesAndTime_AndClearResets()
    {
        RunState.Clear();
        RunState.RegisterEnemyKilled();
        RunState.RegisterEnemyKilled();
        RunState.RegisterCollectible();
        RunState.PlaySeconds = 61.4f;

        Assert.AreEqual(2, RunState.EnemiesKilled);
        Assert.AreEqual(1, RunState.CollectiblesCollected);
        Assert.AreEqual(61, RunState.DurationSeconds);

        RunState.Clear();
        Assert.AreEqual(0, RunState.EnemiesKilled);
        Assert.AreEqual(0, RunState.CollectiblesCollected);
        Assert.AreEqual(0, RunState.DurationSeconds);
    }
}
