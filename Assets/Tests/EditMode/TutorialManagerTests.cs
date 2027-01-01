using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

// Tutorial de la primera partida (issue #103): secuencia por oleadas, fundidos, primera
// vez y reactivación desde ajustes.
public class TutorialManagerTests
{
    private bool hadPref;
    private int prefValue;

    [SetUp]
    public void SetUp()
    {
        // Se guarda el valor real para no tocar el ajuste de quien ejecuta los tests.
        hadPref = PlayerPrefs.HasKey(TutorialManager.CompletedPrefKey);
        prefValue = PlayerPrefs.GetInt(TutorialManager.CompletedPrefKey, 0);
        PlayerPrefs.DeleteKey(TutorialManager.CompletedPrefKey);
    }

    [TearDown]
    public void TearDown()
    {
        if (hadPref)
            PlayerPrefs.SetInt(TutorialManager.CompletedPrefKey, prefValue);
        else
            PlayerPrefs.DeleteKey(TutorialManager.CompletedPrefKey);
        PlayerPrefs.Save();
    }

    [Test]
    public void PrimeraVez_SeMuestra_YAlCompletarloNo()
    {
        Assert.IsTrue(TutorialManager.ShouldShow, "Sin PlayerPrefs es la primera partida.");
        TutorialManager.Completed = true;
        Assert.IsFalse(TutorialManager.ShouldShow);
    }

    [Test]
    public void Ajustes_PuedeReactivarYDesactivarElTutorial()
    {
        TutorialManager.Completed = true;
        TutorialManager.SetEnabled(true);
        Assert.IsTrue(TutorialManager.ShouldShow, "Reactivarlo en ajustes lo vuelve a mostrar.");
        TutorialManager.SetEnabled(false);
        Assert.IsFalse(TutorialManager.ShouldShow);
    }

    [Test]
    public void Oleadas_MensajesSegunControlesReales()
    {
        // Móvil: joystick y disparo automático. PC: WASD y espacio mantenido.
        Assert.AreEqual(
            new[] { "tutorial.move.mobile", "tutorial.shoot.mobile" },
            TutorialSequence.KeysForWave(1, mobile: true));
        Assert.AreEqual(
            new[] { "tutorial.move.desktop", "tutorial.shoot.desktop" },
            TutorialSequence.KeysForWave(1, mobile: false));
        Assert.AreEqual(new[] { "tutorial.collectibles" }, TutorialSequence.KeysForWave(2, true));
        Assert.AreEqual(new[] { "tutorial.healthOrb" }, TutorialSequence.KeysForWave(3, true));
        Assert.IsEmpty(TutorialSequence.KeysForWave(4, true));
    }

    [Test]
    public void Secuencia_SaleEnOrdenSinRepetirOleadas()
    {
        var sequence = new TutorialSequence();
        var seen = new List<string>();

        for (int wave = 1; wave <= 3; wave++)
        {
            sequence.QueueUpToWave(wave, mobile: true);
            sequence.QueueUpToWave(wave, mobile: true); // preguntar dos veces no duplica
            Drain(sequence, seen);
        }

        Assert.AreEqual(
            new[]
            {
                "tutorial.move.mobile", "tutorial.shoot.mobile",
                "tutorial.collectibles", "tutorial.healthOrb",
            },
            seen);
        Assert.IsTrue(sequence.IsComplete);
    }

    [Test]
    public void Secuencia_SiUnaOleadaPasaRapido_NoSePierdenMensajes()
    {
        var sequence = new TutorialSequence();
        var seen = new List<string>();

        sequence.QueueUpToWave(3, mobile: false);
        Drain(sequence, seen);

        Assert.AreEqual(4, seen.Count);
        Assert.AreEqual("tutorial.move.desktop", seen[0]);
        Assert.AreEqual("tutorial.healthOrb", seen[3]);
        Assert.IsTrue(sequence.IsComplete);
    }

    [Test]
    public void Secuencia_NoSeCompletaAntesDeLaUltimaOleada()
    {
        var sequence = new TutorialSequence();
        sequence.QueueUpToWave(2, mobile: true);
        Drain(sequence, new List<string>());
        Assert.IsFalse(sequence.IsComplete);
    }

    [Test]
    public void Muerte_ParaElTutorialSinMarcarloCompletado()
    {
        // Vivo y sin Game Over: el tutorial sigue.
        Assert.IsFalse(TutorialManager.ShouldStopForGameOver(
            playerDead: false, playerDowned: false, gameOverVisible: false));
        // Muerto antes de acabar el tutorial: se esconde y deja de avanzar.
        Assert.IsTrue(TutorialManager.ShouldStopForGameOver(
            playerDead: true, playerDowned: false, gameOverVisible: false));
        // Game Over visible aunque el jugador no conste muerto: también se esconde.
        Assert.IsTrue(TutorialManager.ShouldStopForGameOver(
            playerDead: false, playerDowned: false, gameOverVisible: true));
        // Caído en cooperativo no es fin de partida: puede revivir y el tutorial sigue,
        // salvo que el Game Over ya se vea (ambos caídos).
        Assert.IsFalse(TutorialManager.ShouldStopForGameOver(
            playerDead: true, playerDowned: true, gameOverVisible: false));
        Assert.IsTrue(TutorialManager.ShouldStopForGameOver(
            playerDead: true, playerDowned: true, gameOverVisible: true));

        // Cortar por muerte no marca el tutorial como visto: se repite la próxima partida.
        Assert.IsTrue(TutorialManager.ShouldShow);
    }

    [Test]
    public void Mensaje_EntraYSaleConFundido()
    {
        var sequence = new TutorialSequence();
        sequence.QueueUpToWave(2, mobile: true);

        sequence.Tick(TutorialSequence.FadeSeconds / 2f);
        Assert.AreEqual("tutorial.move.mobile", sequence.CurrentKey);
        Assert.AreEqual(0.5f, sequence.Alpha, 0.001f, "A mitad del fundido de entrada.");

        sequence.Tick(TutorialSequence.FadeSeconds / 2f + TutorialSequence.ShowSeconds / 2f);
        Assert.AreEqual(1f, sequence.Alpha, 0.001f, "Totalmente visible mientras se lee.");

        sequence.Tick(TutorialSequence.ShowSeconds / 2f + TutorialSequence.FadeSeconds / 2f);
        Assert.AreEqual(0.5f, sequence.Alpha, 0.001f, "A mitad del fundido de salida.");

        sequence.Tick(TutorialSequence.FadeSeconds / 2f + TutorialSequence.GapSeconds + 0.1f);
        Assert.IsNull(sequence.CurrentKey);
        Assert.AreEqual(0f, sequence.Alpha, 0.001f);
    }

    [Test]
    public void Textos_ExistenEnAmbosIdiomasYRespetanOrbitronio()
    {
        var keys = new List<string> { "options.tutorial" };
        foreach (bool mobile in new[] { true, false })
            for (int wave = 1; wave <= TutorialSequence.LastWave; wave++)
                keys.AddRange(TutorialSequence.KeysForWave(wave, mobile));

        foreach (var key in keys)
        {
            Assert.IsTrue(LocalizedTexts.TryGet(key, LanguageManager.Language.Spanish, out var spanish), key);
            Assert.IsTrue(LocalizedTexts.TryGet(key, LanguageManager.Language.English, out var english), key);
            // Orbitronio solo lee minúsculas a-z y espacios.
            Assert.IsTrue(Regex.IsMatch(spanish, "^[a-z ]+$"), $"{key} es: {spanish}");
            Assert.IsTrue(Regex.IsMatch(english, "^[a-z ]+$"), $"{key} en: {english}");
        }
    }

    // Avanza la secuencia hasta vaciarla, apuntando cada mensaje nuevo que aparece.
    private static void Drain(TutorialSequence sequence, List<string> seen)
    {
        string last = null;
        for (int i = 0; i < 1000 && (sequence.CurrentKey != null || sequence.HasPending); i++)
        {
            sequence.Tick(0.1f);
            if (sequence.CurrentKey != null && sequence.CurrentKey != last)
            {
                last = sequence.CurrentKey;
                seen.Add(last);
            }
        }
    }
}
