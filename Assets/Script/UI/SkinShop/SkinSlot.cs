using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Una tarjeta de la tienda: una skin con su precio y su botón. La pantalla (SkinShopController)
// crea una por skin a partir de un prefab y le pasa los datos con Bind. El dibujo de la skin es
// un placeholder hasta que estén los definitivos (issue #115).
public class SkinSlot : MonoBehaviour
{
    [Header("Referencias (se enganchan en el prefab)")]
    [SerializeField] private TMP_Text nameText;   // nombre de la skin
    [SerializeField] private TMP_Text actionText; // precio, "equipar" o "equipada"
    [SerializeField] private Image preview;        // dibujo de la skin (placeholder por ahora)
    [SerializeField] private Button button;        // comprar si no se tiene, equipar si se tiene

    private ShopSkinDto skin;
    private Action<ShopSkinDto> onBuy;
    private Action<ShopSkinDto> onEquip;

    private void Awake()
    {
        if (button != null) button.onClick.AddListener(OnClick);
    }

    // placeholderArt puede ser null: entonces se deja el dibujo que traiga el prefab.
    public void Bind(ShopSkinDto data, Sprite placeholderArt, Action<ShopSkinDto> buy, Action<ShopSkinDto> equip)
    {
        skin = data;
        onBuy = buy;
        onEquip = equip;
        if (preview != null && placeholderArt != null) preview.sprite = placeholderArt;
        Refresh();
    }

    public void Refresh()
    {
        if (skin == null) return;

        if (nameText != null)
            nameText.text = LanguageManager.Get($"skin.{skin.id}");

        bool equipped = SkinShop.EquippedFor(skin.character) == skin.id;

        if (actionText != null)
        {
            if (!skin.owned)
                actionText.text = LanguageManager.Format("shop.buy", HudNumberFont.Wrap(skin.price));
            else if (equipped)
                actionText.text = LanguageManager.Get("shop.equipped");
            else
                actionText.text = LanguageManager.Get("shop.equip");
        }

        // Ya equipada: no hace falta volver a tocarla.
        if (button != null) button.interactable = !(skin.owned && equipped);
    }

    private void OnClick()
    {
        if (skin == null) return;
        if (skin.owned) onEquip?.Invoke(skin);
        else onBuy?.Invoke(skin);
    }
}
