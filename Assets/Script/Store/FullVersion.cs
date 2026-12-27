using System;
using UnityEngine;

// Versión completa del juego (issue #342): gratis se juega con Violet; Cyrus, Atlas y Nyx van en un
// pago único. La compra la valida Google Play y aquí se guarda para poder jugar sin conexión.
public static class FullVersion
{
    public const string ProductId = "version_completa";
    public const string FreeCharacter = "Violet";
    private const string PrefKey = "FullVersion";

    public static event Action Changed;

    public static bool Owned => PlayerPrefs.GetInt(PrefKey, 0) == 1;

    public static bool CanPlay(string character) => CanPlay(character, Owned);

    public static bool CanPlay(string character, bool owned) => owned || character == FreeCharacter;

    public static void SetOwned(bool owned)
    {
        if (Owned == owned) return;
        PlayerPrefs.SetInt(PrefKey, owned ? 1 : 0);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    // Sin recarga de dominio al entrar en Play, las suscripciones sobrevivirían entre sesiones.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Changed = null;
}
