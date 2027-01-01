using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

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

    // Fila de cuenta de Opciones (issue #111): 720 en la escena, pero cerrar sesión (300) +
    // estadísticas (260) + borrar cuenta (300) + 2x40 de separación suman 940 y se salían de la
    // ventana (820). La fila debe ensancharse a la suma de sus botones, y adaptarse si se añade
    // otro botón más (p. ej. el de 2FA de otra rama) sin tocar el cálculo.
    [Test]
    public void AccountRow_WidensToFitItsButtons()
    {
        var optionsObject = new GameObject("OptionsMenu");
        var rowObject = new GameObject("FilaCuenta", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        try
        {
            var row = (RectTransform)rowObject.transform;
            row.sizeDelta = new Vector2(720f, 60f);
            var layout = rowObject.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 40f;
            layout.padding = new RectOffset(0, 0, 0, 0);
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            var options = optionsObject.AddComponent<OptionsMenu>();
            options.accountRow = row;

            AddAccountButton(row, "LogoutButton", OptionsMenu.AccountButtonSize.x);
            AddAccountButton(row, "StatsButton", 260f);
            AddAccountButton(row, "DeleteAccountButton", OptionsMenu.AccountButtonSize.x);

            options.FitAccountRow();

            float needed = NeededWidth(row, layout);
            Assert.AreEqual(940f, needed, 0.01f);
            Assert.GreaterOrEqual(row.sizeDelta.x, needed);
            Assert.AreEqual(940f, row.sizeDelta.x, 0.01f);

            // Un cuarto botón en la misma fila: la fila crece sola a la nueva suma.
            AddAccountButton(row, "TwoFactorButton", OptionsMenu.AccountButtonSize.x);
            options.FitAccountRow();

            needed = NeededWidth(row, layout);
            Assert.AreEqual(1280f, needed, 0.01f);
            Assert.GreaterOrEqual(row.sizeDelta.x, needed);
            Assert.AreEqual(1280f, row.sizeDelta.x, 0.01f);
        }
        finally
        {
            Object.DestroyImmediate(optionsObject);
            Object.DestroyImmediate(rowObject);
        }
    }

    private static void AddAccountButton(RectTransform row, string name, float width)
    {
        var button = new GameObject(name, typeof(RectTransform), typeof(Button));
        var rect = (RectTransform)button.transform;
        rect.SetParent(row, false);
        rect.sizeDelta = new Vector2(width, OptionsMenu.AccountButtonSize.y);
    }

    // Suma de anchos de los botones activos + separaciones entre ellos + relleno del layout.
    private static float NeededWidth(RectTransform row, HorizontalLayoutGroup layout)
    {
        float needed = layout.padding.left + layout.padding.right;
        int count = 0;
        for (int i = 0; i < row.childCount; i++)
        {
            var child = row.GetChild(i) as RectTransform;
            if (child == null || !child.gameObject.activeSelf) continue;
            needed += child.rect.width;
            count++;
        }
        if (count > 1) needed += layout.spacing * (count - 1);
        return needed;
    }
}
