using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

// Tienda de skins (issue #115). Las skins se compran con diamantes y el precio lo pone el servidor:
// el cliente solo manda el id. Aquí se guarda el catálogo que devuelve el servidor, el saldo y qué
// skin lleva puesta cada personaje. Lo puesto es solo aspecto, así que va en local (PlayerPrefs).
public static class SkinShop
{
    private const string EquipPrefix = "SkinEquipped_"; // + usuario + nombre del personaje

    // Lo último que devolvió el servidor. null hasta que se carga por primera vez.
    public static ShopSkinsResponse Catalog { get; private set; }
    public static int Diamonds { get; private set; }

    public static event Action Changed;

    public static bool IsLoaded => Catalog != null;

    // Trae el catálogo y el saldo del servidor. false si no hay sesión o falla la red; el jugador
    // puede volver a intentarlo sin perder nada.
    public static async Task<bool> LoadAsync()
    {
        if (ApiManager.Instance == null) return false;
        var response = await ApiManager.Instance.GetShopSkinsAsync();
        if (response == null) return false;

        Use(response);
        return true;
    }

    // Catálogo ya recibido. Si una skin puesta no es del jugador (el servidor manda), se quita.
    public static void Use(ShopSkinsResponse response)
    {
        Catalog = response;
        Diamonds = response.diamonds;
        foreach (string character in (response.skins ?? Array.Empty<ShopSkinDto>()).Select(s => s.character).Distinct())
        {
            string equipped = EquippedFor(character);
            if (equipped != "" && !Owns(equipped)) PlayerPrefs.DeleteKey(EquipKey(character));
        }
        Changed?.Invoke();
    }

    public static void Clear()
    {
        Catalog = null;
        Diamonds = 0;
        Changed?.Invoke();
    }

    // Saldo compartido con las mejoras de stats (issue #202): comprar allí se refleja aquí.
    public static void SetDiamonds(int diamonds)
    {
        Diamonds = diamonds;
        Changed?.Invoke();
    }

    // Skins de un personaje, en el orden que las da el servidor.
    public static ShopSkinDto[] SkinsFor(string character) =>
        Catalog?.skins?.Where(s => string.Equals(s.character, character, StringComparison.OrdinalIgnoreCase)).ToArray() ?? Array.Empty<ShopSkinDto>();

    public static bool Owns(string skinId) =>
        Catalog?.skins?.Any(s => s.id == skinId && s.owned) ?? false;

    // Desbloquea una skin con diamantes. Devuelve "" si fue bien, el código de error del servidor
    // (NOT_ENOUGH_DIAMONDS, SKIN_ALREADY_OWNED...) si lo rechazó, o null si falló la red.
    public static async Task<string> UnlockAsync(string skinId)
    {
        if (ApiManager.Instance == null) return null;
        var response = await ApiManager.Instance.UnlockSkinAsync(skinId);
        if (response == null) return null;
        if (!response.success) return string.IsNullOrEmpty(response.code) ? "error" : response.code;

        // El servidor manda: cobra los diamantes y marca la skin como comprada.
        Diamonds = response.diamonds;
        CharacterUpgrades.SetDiamonds(response.diamonds);
        var skin = Catalog?.skins?.FirstOrDefault(s => s.id == skinId);
        if (skin != null) skin.owned = true;
        Changed?.Invoke();
        return "";
    }

    // El servidor dice "violet" y el juego "Violet": la clave va siempre en minúscula. Lleva también
    // el usuario: en el mismo móvil, otra cuenta o un invitado no heredan la skin puesta.
    private static string EquipKey(string character) =>
        $"{EquipPrefix}{(NetworkManager.Instance != null ? NetworkManager.Instance.UserId : 0)}_{character.ToLowerInvariant()}";

    // Skin puesta para un personaje. "" significa la de serie.
    public static string EquippedFor(string character) =>
        string.IsNullOrEmpty(character) ? "" : PlayerPrefs.GetString(EquipKey(character), "");

    // Solo se puede poner una skin que ya se tenga. Pasar "" o null vuelve a la de serie.
    public static void Equip(string character, string skinId)
    {
        if (!string.IsNullOrEmpty(skinId) && !Owns(skinId)) return;
        PlayerPrefs.SetString(EquipKey(character), skinId ?? "");
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    // Sin recarga de dominio al entrar en Play, el catálogo sobreviviría entre sesiones.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Catalog = null;
        Diamonds = 0;
        Changed = null;
    }
}
