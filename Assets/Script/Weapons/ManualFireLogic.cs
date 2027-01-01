using UnityEngine;

// Ajuste de Opciones (issue #252): disparo automatico (como siempre) o manual con un
// segundo joystick. Se guarda en PlayerPrefs y se mantiene al reiniciar el juego.
public static class ManualFireSettings
{
    public const string PrefKey = "manual_fire";

    public static bool Manual
    {
        get => PlayerPrefs.GetInt(PrefKey, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(PrefKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}

// Que pasa al soltar el joystick de disparo (issue #252).
public enum ManualFireRelease
{
    // Soltar en el centro tras haber apuntado (o mantener sin arrastrar): no se dispara.
    Cancel,
    // Soltar fuera de la zona muerta: se dispara en la direccion marcada.
    FireManual,
    // Toque corto sin arrastrar: se dispara al objetivo automatico.
    FireAutomatic
}

// Logica pura del disparo manual, sin escena: la cubren los tests EditMode.
public static class ManualFireLogic
{
    // Misma zona muerta que el joystick de movimiento: dentro de ella no hay direccion.
    public const float DeadZone = 0.15f;
    // Un toque mas largo que esto sin arrastrar ya no es un toque corto: cancela.
    public const float TapMaxDuration = 0.35f;

    // duration: segundos con el dedo puesto. maxMagnitude: mayor inclinacion alcanzada
    // (0-1, sin zona muerta). releaseMagnitude: inclinacion al soltar (0-1).
    public static ManualFireRelease ClassifyRelease(float duration, float maxMagnitude, float releaseMagnitude)
    {
        if (releaseMagnitude > DeadZone)
            return ManualFireRelease.FireManual;

        // Solto en el centro: si habia apuntado, es una cancelacion; si nunca salio del
        // centro y fue un toque corto, dispara al objetivo automatico.
        bool aimed = maxMagnitude > DeadZone;
        if (!aimed && duration <= TapMaxDuration)
            return ManualFireRelease.FireAutomatic;

        return ManualFireRelease.Cancel;
    }

    // El joystick de movimiento va a la derecha y con modo zurdo (#232) a la izquierda;
    // el de disparo siempre en el lado contrario.
    public static bool FireJoystickOnLeft(bool leftHanded) => !leftHanded;

    // Alcance de la bala: lo que recorre antes de desaparecer.
    public static float BulletRange(float speed, float lifeTime) => speed * lifeTime;

    // Fin de la linea de tiro desde el punto de disparo en la direccion apuntada.
    public static Vector2 AimLineEnd(Vector2 firePoint, Vector2 direction, float range)
    {
        if (direction.sqrMagnitude <= 0.0001f || range <= 0f) return firePoint;
        return firePoint + direction.normalized * range;
    }

    // Segundos entre disparos con la cadencia actual (el arma pesada la multiplica).
    public static float ShotInterval(float fireRate, bool heavyWeaponActive, float heavyWeaponFireRateMultiplier)
    {
        float rate = fireRate * (heavyWeaponActive ? heavyWeaponFireRateMultiplier : 1f);
        return rate > 0f ? 1f / rate : 0f;
    }

    // Al soltar se dispara respetando la cadencia: si aun no toca, el disparo espera
    // en cola (uno solo) hasta que la cadencia lo permite.
    public static bool ShouldQueueShot(float now, float nextShotTime) => now < nextShotTime;

    // Modo manual solo para la nave local de verdad: en cooperativo la identidad la
    // manda PlayerSync tras su Init (en Awake el mando de la copia remota aun esta
    // encendido y no vale como prueba de local). Sin PlayerSync (solitario sin
    // spawner) vale el mando encendido. La copia remota nunca entra en manual:
    // sigue disparando en automatico como siempre.
    public static bool IsManualMode(bool settingEnabled, bool mobileOrEditor,
        bool hasPlayerSync, bool syncIsLocal, bool controllerEnabled) =>
        settingEnabled && mobileOrEditor &&
        (hasPlayerSync ? syncIsLocal : controllerEnabled);

    // Con la nave muerta (o el arma apagada, o en pausa) no se apunta ni se dispara:
    // el joystick se oculta y ningun gesto en curso ni disparo en cola sale tras morir.
    public static bool CanUseManualFire(bool manualMode, bool weaponActive,
        bool playerDead, bool paused) =>
        manualMode && weaponActive && !playerDead && !paused;
}
