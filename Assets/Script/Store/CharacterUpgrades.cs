using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

// Mejoras de stats con diamantes (issue #202). Niveles, precios y porcentajes los pone el servidor
// (UpgradeCatalog en el backend); aquí solo se guarda lo último que devolvió para enseñarlo en el
// panel y aplicarlo al aparecer la nave. Sin sesión o sin cargar, no hay mejoras: stats de serie.
//
// Cooperativo: cada jugador aplica sus mejoras a su propia nave en su cliente. La vida y la
// velocidad son locales (la copia del otro jugador no simula vida: el daño se reenvía a su dueño)
// y el daño viaja ya como entero en cada impacto, así que no hay desincronización nueva.
public static class CharacterUpgrades
{
    public const string Health = "health";
    public const string Speed = "speed";
    public const string Damage = "damage";

    // Lo último que devolvió el servidor. null hasta que se carga por primera vez.
    public static UpgradesResponse Catalog { get; private set; }
    public static int Diamonds { get; private set; }

    public static event Action Changed;

    public static bool IsLoaded => Catalog != null;

    // Cuenta dueña del catálogo cargado: si cambia la sesión, lo cargado deja de aplicar.
    private static int ownerUserId;

    private static int CurrentUserId => NetworkManager.Instance != null ? NetworkManager.Instance.UserId : 0;

    // Trae el catálogo y el saldo del servidor. false si no hay sesión o falla la red.
    public static async Task<bool> LoadAsync()
    {
        if (ApiManager.Instance == null) return false;
        var response = await ApiManager.Instance.GetUpgradesAsync();
        if (response == null) return false;

        Use(response);
        return true;
    }

    public static void Use(UpgradesResponse response)
    {
        Catalog = response;
        Diamonds = response.diamonds;
        ownerUserId = CurrentUserId;
        Changed?.Invoke();
    }

    public static void Clear()
    {
        Catalog = null;
        Diamonds = 0;
        ownerUserId = 0;
        Changed?.Invoke();
    }

    // Saldo compartido con la tienda de skins: comprar en un sitio se refleja en el otro.
    public static void SetDiamonds(int diamonds)
    {
        Diamonds = diamonds;
        Changed?.Invoke();
    }

    // Mejoras de un personaje, en el orden que las da el servidor.
    public static UpgradeDto[] For(string character) =>
        Catalog?.upgrades?.Where(u => string.Equals(u.character, character, StringComparison.OrdinalIgnoreCase))
            .ToArray() ?? Array.Empty<UpgradeDto>();

    public static UpgradeDto Find(string character, string stat) =>
        Catalog?.upgrades?.FirstOrDefault(u =>
            string.Equals(u.character, character, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(u.stat, stat, StringComparison.OrdinalIgnoreCase));

    // Compra el siguiente nivel. Devuelve "" si fue bien, el código de error del servidor
    // (NOT_ENOUGH_DIAMONDS, UPGRADE_MAXED...) si lo rechazó, o null si falló la red.
    public static async Task<string> BuyAsync(UpgradeDto upgrade)
    {
        if (ApiManager.Instance == null || upgrade == null) return null;
        var response = await ApiManager.Instance.BuyUpgradeAsync(
            upgrade.character, upgrade.stat, upgrade.level);
        if (response == null) return null;
        if (!response.success)
        {
            // El nivel ya no era el que se veía: recargar para enseñar el real.
            if (response.code == "UPGRADE_OUTDATED") await LoadAsync();
            return string.IsNullOrEmpty(response.code) ? "error" : response.code;
        }

        // El servidor manda: cobra los diamantes y sube el nivel.
        Diamonds = response.diamonds;
        upgrade.level = response.level;
        upgrade.nextCost = response.nextCost;
        SkinShop.SetDiamonds(response.diamonds);
        Changed?.Invoke();
        return "";
    }

    // ── Aplicar al aparecer la nave ──────────────────────────────────────────

    private static float MultiplierFor(string character, string stat)
    {
        if (Catalog == null || ownerUserId != CurrentUserId) return 1f;
        var upgrade = Find(character, stat);
        if (upgrade == null) return 1f;
        return Multiplier(upgrade.level, upgrade.percentPerLevel, upgrade.maxLevel);
    }

    // Multiplicador de una mejora: +percentPerLevel % por nivel, sin pasar del tope.
    public static float Multiplier(int level, int percentPerLevel, int maxLevel) =>
        1f + Mathf.Clamp(level, 0, Mathf.Max(maxLevel, 0)) * percentPerLevel / 100f;

    public static int UpgradedHealth(string character, int baseHealth) =>
        Mathf.RoundToInt(baseHealth * MultiplierFor(character, Health));

    public static float UpgradedSpeed(string character, float baseSpeed) =>
        baseSpeed * MultiplierFor(character, Speed);

    public static float DamageMultiplier(string character) => MultiplierFor(character, Damage);

    // Sin recarga de dominio al entrar en Play, el catálogo sobreviviría entre sesiones.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Catalog = null;
        Diamonds = 0;
        ownerUserId = 0;
        Changed = null;
    }
}

// Daño mejorado en balas enteras: el daño de cada bala es un entero (1 de serie) y un +5 % no
// cabe en una bala. Se acumula la fracción y cuando suma una bala entera, esa bala hace +1: el
// daño medio sube el porcentaje comprado sin tocar el pipeline de daño (enemigos, cooperativo).
public class DamageAccumulator
{
    private float pending;

    // Daño extra para la siguiente bala de daño base dado, con el multiplicador comprado.
    public int ExtraFor(int baseDamage, float multiplier)
    {
        if (baseDamage <= 0 || multiplier <= 1f) return 0;
        pending += baseDamage * (multiplier - 1f);
        int extra = Mathf.FloorToInt(pending + 0.0001f);
        pending -= extra;
        return extra;
    }
}
