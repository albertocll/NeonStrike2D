using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Pantalla de la tienda de skins (issue #115), creada por código sobre la selección de personaje:
// no hay nada que montar en la escena. Pide al servidor el catálogo y el saldo, y gestiona comprar
// (con diamantes) y equipar. Los precios y el saldo los decide el servidor; aquí se enseñan.
public class SkinShopController : MonoBehaviour
{
    private const int Columns = 4; // una por personaje: arriba la primera skin y abajo la segunda
    private const float SlotSpacing = 20f;
    private static readonly Vector2 WindowSize = new(1640f, 840f);
    private static readonly Color DiamondsColor = new(0f, 0.898f, 1f, 1f);

    private readonly List<SkinSlot> slots = new();
    private Button buttonTemplate;
    private Func<string, Sprite> shipOf;
    private RectTransform grid;
    private TMP_Text diamondsText;
    private TMP_Text statusText;
    private bool busy;

    // windowTemplate da el marco, closeTemplate la equis y buttonTemplate la fuente y los botones.
    public static SkinShopController Create(Transform canvas, Image windowTemplate, Button closeTemplate,
        Button buttonTemplate, Func<string, Sprite> shipOf)
    {
        var go = new GameObject("SkinShopPanel", typeof(RectTransform));
        go.SetActive(false);
        go.transform.SetParent(canvas, false);
        MenuUiFactory.Stretch((RectTransform)go.transform);

        // Fondo oscuro que tapa los botones de detrás.
        var shade = go.AddComponent<Image>();
        shade.color = new Color(0f, 0f, 0f, 0.8f);

        var shop = go.AddComponent<SkinShopController>();
        shop.buttonTemplate = buttonTemplate;
        shop.shipOf = shipOf;
        shop.BuildWindow(windowTemplate, closeTemplate);
        return shop;
    }

    private void BuildWindow(Image windowTemplate, Button closeTemplate)
    {
        var window = new GameObject("Window", typeof(RectTransform)).AddComponent<Image>();
        window.transform.SetParent(transform, false);
        window.sprite = windowTemplate.sprite;
        window.type = windowTemplate.type;
        window.color = windowTemplate.color;
        window.pixelsPerUnitMultiplier = windowTemplate.pixelsPerUnitMultiplier;
        window.rectTransform.sizeDelta = WindowSize;

        var label = buttonTemplate.GetComponentInChildren<TMP_Text>(true);
        var title = MenuUiFactory.CreateText(label, window.transform, "Title", "shop.title", new Vector2(700f, 70f), 48f, false);
        title.rectTransform.anchoredPosition = new Vector2(0f, 330f);

        diamondsText = CreateLine(label, window.transform, "Diamonds", new Vector2(420f, 60f), 28f);
        diamondsText.rectTransform.anchoredPosition = new Vector2(-520f, 330f);
        diamondsText.alignment = TextAlignmentOptions.MidlineLeft;
        diamondsText.color = DiamondsColor;

        statusText = CreateLine(label, window.transform, "Status", new Vector2(1400f, 44f), 30f);
        statusText.rectTransform.anchoredPosition = new Vector2(0f, -338f);

        grid = new GameObject("Grid", typeof(RectTransform)).GetComponent<RectTransform>();
        grid.SetParent(window.transform, false);
        grid.anchoredPosition = new Vector2(0f, -15f);
        grid.sizeDelta = new Vector2(Columns * (SkinSlot.Size.x + SlotSpacing), 2f * SkinSlot.Size.y + SlotSpacing);
        var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
        layout.cellSize = SkinSlot.Size;
        layout.spacing = new Vector2(SlotSpacing, SlotSpacing);
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.startAxis = GridLayoutGroup.Axis.Vertical; // el servidor manda las dos de cada personaje seguidas
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = Columns;

        var close = Instantiate(closeTemplate, window.transform);
        close.name = "ButtonClose";
        close.onClick = new Button.ButtonClickedEvent();
        close.onClick.AddListener(Close);
    }

    // Texto que se escribe desde aquí, sin traducción automática: lleva cifras o cambia de mensaje.
    private static TMP_Text CreateLine(TMP_Text template, Transform parent, string name, Vector2 size, float fontSize)
    {
        var text = MenuUiFactory.CreateText(template, parent, name, "shop.title", size, fontSize, false);
        MenuUiFactory.RemoveKey(text);
        text.text = "";
        return text;
    }

    public async void Open()
    {
        gameObject.SetActive(true);
        if (NetworkManager.Instance == null || string.IsNullOrEmpty(NetworkManager.Instance.Token))
        {
            SetStatus("shop.needLogin");
            return;
        }

        SetStatus("shop.loading");
        bool ok = await SkinShop.LoadAsync();
        if (this == null) return; // la escena pudo cerrarse mientras cargaba
        SetStatus(ok ? null : "shop.offline");
    }

    public void Close() => gameObject.SetActive(false);

    private void OnEnable()
    {
        SkinShop.Changed += Refresh;
        LanguageManager.Changed += RefreshTexts;
        Refresh();
    }

    private void OnDisable()
    {
        SkinShop.Changed -= Refresh;
        LanguageManager.Changed -= RefreshTexts;
    }

    // Al recibir el catálogo se crean las tarjetas de nuevo; comprar o equipar solo las refresca.
    private void Refresh()
    {
        if (SkinShop.Catalog != shown) Build();
        foreach (var slot in slots) slot.Refresh();
        RefreshTexts();
    }

    private ShopSkinsResponse shown;

    private void Build()
    {
        foreach (var slot in slots) Destroy(slot.gameObject);
        slots.Clear();
        shown = SkinShop.Catalog;
        if (shown?.skins == null) return;

        foreach (var skin in shown.skins)
            if (SkinLook.Exists(skin.id)) // una skin más nueva que esta versión del juego no se puede enseñar
                slots.Add(SkinSlot.Create(grid, buttonTemplate, skin, shipOf(skin.character), Buy, Equip));
    }

    private async void Buy(ShopSkinDto skin)
    {
        if (busy) return;
        busy = true;
        string code = await SkinShop.UnlockAsync(skin.id);
        busy = false;
        if (this == null) return;

        if (code == null) SetStatus("shop.offline");            // falló la red
        else if (code != "") SetStatus(ServerErrorKey(code));   // el servidor lo rechazó
        else
        {
            SetStatus(null);
            SkinShop.Equip(skin.character, skin.id); // recién comprada, puesta
        }
    }

    // Pulsar la que ya está puesta la quita y vuelve a la de serie.
    private void Equip(ShopSkinDto skin)
    {
        bool equipped = SkinShop.EquippedFor(skin.character) == skin.id;
        SkinShop.Equip(skin.character, equipped ? "" : skin.id);
        SetStatus(null);
    }

    private string statusKey;

    private void SetStatus(string key)
    {
        statusKey = key;
        RefreshTexts();
    }

    private void RefreshTexts()
    {
        diamondsText.text = SkinShop.IsLoaded
            ? LanguageManager.Format("select.diamonds", HudNumberFont.Wrap(SkinShop.Diamonds))
            : "";
        statusText.text = string.IsNullOrEmpty(statusKey) ? "" : LanguageManager.Get(statusKey);
    }

    // Traduce el código del servidor a una clave de texto; si no está mapeado, usa un genérico.
    private static string ServerErrorKey(string code) =>
        LocalizedTexts.TryGetCodeKey(code, out var key) ? key : "shop.error";
}
