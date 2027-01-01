using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Una tarjeta de la tienda: la nave con los colores de la skin, su nombre y un botón. Comprar pide
// dos toques, para no gastar diamantes sin querer.
public class SkinSlot : MonoBehaviour
{
    public static readonly Vector2 Size = new(370f, 285f);

    private static readonly Color EquippedColor = new(0f, 0.898f, 1f, 1f);
    private static readonly Vector2 PreviewSize = new(300f, 140f);
    private static readonly Vector2 ButtonSize = new(290f, 70f);
    private const float NameFontSize = 34f;
    private const float ButtonFontSize = 32f;

    private static SkinSlot confirming; // la tarjeta que espera el segundo toque

    private ShopSkinDto skin;
    private Action<ShopSkinDto> onBuy;
    private Action<ShopSkinDto> onEquip;
    private Button button;
    private TMP_Text nameText;
    private TMP_Text actionText;
    private Color nameColor;

    public static SkinSlot Create(Transform parent, Button buttonTemplate, ShopSkinDto skin, Sprite ship,
        Action<ShopSkinDto> buy, Action<ShopSkinDto> equip)
    {
        var go = new GameObject($"Skin_{skin.id}", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        ((RectTransform)go.transform).sizeDelta = Size;

        var slot = go.AddComponent<SkinSlot>();
        slot.skin = skin;
        slot.onBuy = buy;
        slot.onEquip = equip;
        slot.Build(buttonTemplate, ship);
        slot.Refresh();
        return slot;
    }

    private void Build(Button buttonTemplate, Sprite ship)
    {
        var preview = new GameObject("Preview", typeof(RectTransform)).AddComponent<Image>();
        preview.transform.SetParent(transform, false);
        preview.sprite = ship;
        preview.enabled = ship != null;
        preview.preserveAspect = true;
        preview.raycastTarget = false;
        preview.material = SkinLook.MaterialOf(skin.id);
        preview.rectTransform.sizeDelta = PreviewSize;
        preview.rectTransform.anchoredPosition = new Vector2(0f, 65f);

        var label = buttonTemplate.GetComponentInChildren<TMP_Text>(true);
        nameText = MenuUiFactory.CreateText(label, transform, "Name", $"skin.{skin.id}", new Vector2(Size.x, 40f), NameFontSize, false);
        nameText.rectTransform.anchoredPosition = new Vector2(0f, -28f);
        nameColor = nameText.color;

        button = MenuUiFactory.CloneButton(buttonTemplate, transform, "ActionButton", "shop.equip", ButtonSize, ButtonFontSize, OnClick);
        var rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, -92f);
        UiStyle.Apply(button, UiButtonVariant.Principal);
        actionText = button.GetComponentInChildren<TMP_Text>(true);
        // El precio va dentro del texto: lo escribe Refresh y no la traducción automática.
        MenuUiFactory.RemoveKey(actionText);
    }

    private void OnEnable()
    {
        LanguageManager.Changed += Refresh;
        FullVersion.Changed += Refresh;
    }

    private void OnDisable()
    {
        LanguageManager.Changed -= Refresh;
        FullVersion.Changed -= Refresh;
        if (confirming == this) confirming = null;
    }

    public void Refresh()
    {
        if (skin == null || actionText == null) return;

        bool equipped = skin.owned && SkinShop.EquippedFor(skin.character) == skin.id;
        nameText.color = equipped ? EquippedColor : nameColor;

        // Personaje de la versión completa que aún no se tiene: su skin se ve, pero no se vende.
        bool locked = !skin.owned && !CanPlayCharacter();
        button.interactable = !locked;

        if (locked) actionText.text = LanguageManager.Get("shop.locked");
        else if (equipped) actionText.text = LanguageManager.Get("shop.remove");
        else if (skin.owned) actionText.text = LanguageManager.Get("shop.equip");
        else if (confirming == this) actionText.text = LanguageManager.Get("shop.confirm");
        else actionText.text = LanguageManager.Format("shop.buy", HudNumberFont.Wrap(skin.price));
    }

    // El servidor manda el personaje en minúscula y FullVersion usa el nombre del juego.
    private bool CanPlayCharacter() =>
        FullVersion.CanPlay(char.ToUpperInvariant(skin.character[0]) + skin.character.Substring(1));

    private void OnClick()
    {
        SkinSlot previous = confirming;
        confirming = null;
        if (previous != null && previous != this) previous.Refresh();

        if (skin.owned)
        {
            onEquip?.Invoke(skin);
        }
        else if (previous == this)
        {
            onBuy?.Invoke(skin);
        }
        else
        {
            confirming = this;
        }
        Refresh();
    }
}
