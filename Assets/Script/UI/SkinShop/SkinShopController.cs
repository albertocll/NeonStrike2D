using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Pantalla de la tienda de skins (issue #115). Pide al servidor el catálogo y el saldo, crea una
// tarjeta por skin y gestiona comprar (con diamantes) y equipar. No toca precios ni saldo por su
// cuenta: todo lo decide el servidor, aquí solo se enseña y se pide.
//
// Falta por montar en Unity, encima de este script: la escena/panel, el prefab de SkinSlot y los
// dibujos de cada skin (ahora van con un placeholder). Los nombres de las skins salen de
// LocalizedTexts con la clave "skin.<id>".
public class SkinShopController : MonoBehaviour
{
    [Header("Montaje")]
    [SerializeField] private Transform slotContainer; // donde se cuelgan las tarjetas
    [SerializeField] private SkinSlot slotPrefab;     // prefab de una tarjeta
    [SerializeField] private Sprite placeholderArt;   // dibujo temporal mientras no hay los de verdad

    [Header("Textos (opcionales)")]
    [SerializeField] private TMP_Text diamondsText; // saldo arriba
    [SerializeField] private TMP_Text statusText;   // "cargando tienda", errores, etc.

    private readonly List<SkinSlot> slots = new();

    private async void Start()
    {
        SkinShop.Changed += OnShopChanged;

        SetStatus("shop.loading");
        bool ok = await SkinShop.LoadAsync();
        if (this == null) return; // la pantalla pudo cerrarse mientras cargaba

        if (!ok)
        {
            SetStatus("shop.offline");
            return;
        }
        ClearStatus();
        Build();
    }

    private void OnDestroy() => SkinShop.Changed -= OnShopChanged;

    // Crea una tarjeta por skin. Solo se llama una vez; los cambios posteriores solo refrescan.
    private void Build()
    {
        if (slotContainer == null || slotPrefab == null || SkinShop.Catalog?.skins == null) return;

        foreach (var skin in SkinShop.Catalog.skins)
        {
            var slot = Instantiate(slotPrefab, slotContainer);
            slot.Bind(skin, placeholderArt, Buy, Equip);
            slots.Add(slot);
        }
        RefreshDiamonds();
    }

    private async void Buy(ShopSkinDto skin)
    {
        string code = await SkinShop.UnlockAsync(skin.id);
        if (this == null) return;

        if (code == null) SetStatus("shop.offline");            // falló la red
        else if (code != "") SetStatus(ServerErrorKey(code));   // el servidor lo rechazó
        else ClearStatus();                                     // comprada: OnShopChanged refresca
    }

    private void Equip(ShopSkinDto skin)
    {
        // Pulsar la que ya está puesta la quita y vuelve a la de serie.
        bool equipped = SkinShop.EquippedFor(skin.character) == skin.id;
        SkinShop.Equip(skin.character, equipped ? "" : skin.id);
    }

    private void OnShopChanged()
    {
        foreach (var slot in slots)
            if (slot != null) slot.Refresh();
        RefreshDiamonds();
    }

    private void RefreshDiamonds()
    {
        if (diamondsText != null)
            diamondsText.text = LanguageManager.Format("select.diamonds", HudNumberFont.Wrap(SkinShop.Diamonds));
    }

    private void SetStatus(string key)
    {
        if (statusText == null) return;
        statusText.text = LanguageManager.Get(key);
        statusText.gameObject.SetActive(true);
    }

    private void ClearStatus()
    {
        if (statusText != null) statusText.gameObject.SetActive(false);
    }

    // Traduce el código del servidor a una clave de texto; si no está mapeado, usa un genérico.
    private static string ServerErrorKey(string code) =>
        LocalizedTexts.TryGetCodeKey(code, out var key) ? key : "shop.error";
}
