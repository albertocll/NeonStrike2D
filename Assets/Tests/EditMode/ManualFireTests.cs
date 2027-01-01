using NUnit.Framework;
using UnityEngine;

// #252: disparo manual con un segundo joystick. Estos tests cubren la logica pura
// (que pasa al soltar, lado segun modo zurdo, linea de tiro, cadencia y ajuste
// guardado); el gesto en pantalla se prueba en Android.
public class ManualFireTests
{
    private const float Tolerance = 0.0001f;

    [Test]
    public void SoltarFueraDelCentro_DisparaEnLaDireccionMarcada()
    {
        Assert.AreEqual(ManualFireRelease.FireManual,
            ManualFireLogic.ClassifyRelease(0.8f, 1f, 0.9f));
        // Justo fuera de la zona muerta tambien dispara.
        Assert.AreEqual(ManualFireRelease.FireManual,
            ManualFireLogic.ClassifyRelease(0.2f, 0.2f, ManualFireLogic.DeadZone + 0.01f));
    }

    [Test]
    public void ToqueCortoSinArrastrar_DisparaAlObjetivoAutomatico()
    {
        Assert.AreEqual(ManualFireRelease.FireAutomatic,
            ManualFireLogic.ClassifyRelease(0.1f, 0f, 0f));
        Assert.AreEqual(ManualFireRelease.FireAutomatic,
            ManualFireLogic.ClassifyRelease(ManualFireLogic.TapMaxDuration, 0.1f, 0.05f));
    }

    [Test]
    public void VolverAlCentro_Cancela()
    {
        // Apunto lejos y volvio al centro antes de soltar: no dispara.
        Assert.AreEqual(ManualFireRelease.Cancel,
            ManualFireLogic.ClassifyRelease(0.9f, 1f, 0f));
        Assert.AreEqual(ManualFireRelease.Cancel,
            ManualFireLogic.ClassifyRelease(0.3f, 0.8f, ManualFireLogic.DeadZone));
    }

    [Test]
    public void MantenerSinArrastrar_NoEsToqueCorto()
    {
        Assert.AreEqual(ManualFireRelease.Cancel,
            ManualFireLogic.ClassifyRelease(ManualFireLogic.TapMaxDuration + 0.5f, 0f, 0f));
    }

    [Test]
    public void JoystickDeDisparo_EnElLadoContrarioAlDeMovimiento()
    {
        // Sin modo zurdo el de movimiento va a la derecha: el de disparo, a la izquierda.
        Assert.IsTrue(ManualFireLogic.FireJoystickOnLeft(leftHanded: false));
        // Con modo zurdo (#232) los dos cambian de lado.
        Assert.IsFalse(ManualFireLogic.FireJoystickOnLeft(leftHanded: true));
    }

    [Test]
    public void LineaDeTiro_ConElAlcanceDeLaBala()
    {
        // Bala del jugador: velocidad 14 y vida 1,2 s en su prefab.
        float range = ManualFireLogic.BulletRange(14f, 1.2f);
        Assert.AreEqual(16.8f, range, Tolerance);

        Vector2 end = ManualFireLogic.AimLineEnd(new Vector2(2f, 3f), Vector2.up, range);
        Assert.AreEqual(2f, end.x, Tolerance);
        Assert.AreEqual(3f + 16.8f, end.y, Tolerance);

        // La direccion se normaliza: arrastrar mas lejos no alarga la linea.
        Vector2 far = ManualFireLogic.AimLineEnd(Vector2.zero, new Vector2(10f, 0f), range);
        Assert.AreEqual(16.8f, far.x, Tolerance);
    }

    [Test]
    public void Cadencia_RespetaElArmaPesada()
    {
        Assert.AreEqual(0.2f, ManualFireLogic.ShotInterval(5f, false, 0.5f), Tolerance);
        // Arma pesada con multiplicador 0,5: mitad de cadencia, doble espera.
        Assert.AreEqual(0.4f, ManualFireLogic.ShotInterval(5f, true, 0.5f), Tolerance);
    }

    [Test]
    public void SoltarAntesDeQueToque_ElDisparoEsperaEnCola()
    {
        Assert.IsTrue(ManualFireLogic.ShouldQueueShot(now: 1f, nextShotTime: 1.2f));
        Assert.IsFalse(ManualFireLogic.ShouldQueueShot(now: 1.2f, nextShotTime: 1.2f));
        Assert.IsFalse(ManualFireLogic.ShouldQueueShot(now: 2f, nextShotTime: 1.2f));
    }

    [Test]
    public void Cooperativo_LaCopiaRemotaNuncaEntraEnManual()
    {
        // Aunque en Awake su mando aun este encendido: manda PlayerSync tras su Init,
        // asi que la remota no crea joystick y sigue disparando en automatico.
        Assert.IsFalse(ManualFireLogic.IsManualMode(
            settingEnabled: true, mobileOrEditor: true,
            hasPlayerSync: true, syncIsLocal: false, controllerEnabled: true));

        // La local si entra, y sigue en manual aunque caiga y se le apague el mando
        // (al revivir no tiene que volver a automatico).
        Assert.IsTrue(ManualFireLogic.IsManualMode(
            settingEnabled: true, mobileOrEditor: true,
            hasPlayerSync: true, syncIsLocal: true, controllerEnabled: true));
        Assert.IsTrue(ManualFireLogic.IsManualMode(
            settingEnabled: true, mobileOrEditor: true,
            hasPlayerSync: true, syncIsLocal: true, controllerEnabled: false));
    }

    [Test]
    public void SinPlayerSync_MandaElMandoEncendido()
    {
        Assert.IsTrue(ManualFireLogic.IsManualMode(
            settingEnabled: true, mobileOrEditor: true,
            hasPlayerSync: false, syncIsLocal: false, controllerEnabled: true));
        Assert.IsFalse(ManualFireLogic.IsManualMode(
            settingEnabled: true, mobileOrEditor: true,
            hasPlayerSync: false, syncIsLocal: false, controllerEnabled: false));

        // Ajuste apagado o PC: ni la nave local entra en manual.
        Assert.IsFalse(ManualFireLogic.IsManualMode(
            settingEnabled: false, mobileOrEditor: true,
            hasPlayerSync: true, syncIsLocal: true, controllerEnabled: true));
        Assert.IsFalse(ManualFireLogic.IsManualMode(
            settingEnabled: true, mobileOrEditor: false,
            hasPlayerSync: true, syncIsLocal: true, controllerEnabled: true));
    }

    [Test]
    public void Muerta_NoApuntaNiDispara()
    {
        Assert.IsTrue(ManualFireLogic.CanUseManualFire(
            manualMode: true, weaponActive: true, playerDead: false, paused: false));

        // Muerta: ni gesto en curso ni disparo en cola salen, y el joystick se oculta
        // para no tapar el fin de partida.
        Assert.IsFalse(ManualFireLogic.CanUseManualFire(
            manualMode: true, weaponActive: true, playerDead: true, paused: false));
        Assert.IsFalse(ManualFireLogic.CanUseManualFire(
            manualMode: true, weaponActive: false, playerDead: false, paused: false));
        Assert.IsFalse(ManualFireLogic.CanUseManualFire(
            manualMode: true, weaponActive: true, playerDead: false, paused: true));
        Assert.IsFalse(ManualFireLogic.CanUseManualFire(
            manualMode: false, weaponActive: true, playerDead: false, paused: false));
    }

    [Test]
    public void Ajuste_SeGuardaEnPlayerPrefs()
    {
        bool original = ManualFireSettings.Manual;
        try
        {
            ManualFireSettings.Manual = true;
            Assert.AreEqual(1, PlayerPrefs.GetInt(ManualFireSettings.PrefKey, 0));
            Assert.IsTrue(ManualFireSettings.Manual);

            ManualFireSettings.Manual = false;
            Assert.AreEqual(0, PlayerPrefs.GetInt(ManualFireSettings.PrefKey, 0));
            Assert.IsFalse(ManualFireSettings.Manual);
        }
        finally
        {
            ManualFireSettings.Manual = original;
        }
    }
}
