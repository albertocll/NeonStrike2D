using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Panel de mejoras de stats con diamantes (issue #202), creado por código sobre la selección de
// personaje, igual que la tienda de skins: no hay nada que montar en la escena. Una columna por
// personaje con vida, velocidad y daño; comprar pide dos toques para no gastar sin querer.
// Ningún personaje se bloquea aquí: los de la versión completa enseñan "bloqueada" hasta tenerla,
// como sus skins, para no vender mejoras de una nave que aún no se puede usar.
public class UpgradesController : MonoBehaviour
{
    private static readonly Vector2 WindowSize = new(1640f, 840f);
    private static readonly Vector2 ButtonSize = new(290f, 64f);
    private const float ColumnWidth = 370f;
    private const float ColumnSpacing = 410f;

    private readonly List<Row> rows = new();
    private Button buttonTemplate;
    private Func<string, Sprite> shipOf;
    private RectTransform window;
    private TMP_Text statusText;
    private bool busy;
    private Row confirming;

    private class Row
    {
        public UpgradeDto Upgrade;
        public TMP_Text StatText;
        public TMP_Text LevelText;
        public TMP_Text ActionText;
        public Button Button;
    }

    public static UpgradesController Create(Transform canvas, Image windowTemplate, Button closeTemplate,
        Button buttonTemplate, Func<string, Sprite> shipOf)
    {
        var go = new GameObject("UpgradesPanel", typeof(RectTransform));
        go.SetActive(false);
        go.transform.SetParent(canvas, false);
        MenuUiFactory.Stretch((RectTransform)go.transform);

        // Fondo oscuro que tapa los botones de detrás.
        var shade = go.AddComponent<Image>();
        shade.color = new Color(0f, 0f, 0f, 0.8f);

        var panel = go.AddComponent<UpgradesController>();
        panel.buttonTemplate = buttonTemplate;
        panel.shipOf = shipOf;
        panel.BuildWindow(windowTemplate, closeTemplate);
        return panel;
    }

    private void BuildWindow(Image windowTemplate, Button closeTemplate)
    {
        var image = new GameObject("Window", typeof(RectTransform)).AddComponent<Image>();
        image.transform.SetParent(transform, false);
        image.sprite = windowTemplate.sprite;
        image.type = windowTemplate.type;
        image.color = windowTemplate.color;
        image.pixelsPerUnitMultiplier = windowTemplate.pixelsPerUnitMultiplier;
        image.rectTransform.sizeDelta = WindowSize;
        window = image.rectTransform;

        var label = buttonTemplate.GetComponentInChildren<TMP_Text>(true);
        var title = MenuUiFactory.CreateText(label, window, "Title", "upgrades.title", new Vector2(900f, 70f), 58f, false);
        title.rectTransform.anchoredPosition = new Vector2(0f, 330f);

        statusText = CreateLine(label, window, "Status", new Vector2(1400f, 44f), 34f);
        statusText.rectTransform.anchoredPosition = new Vector2(0f, -338f);

        var close = Instantiate(closeTemplate, window);
        close.name = "ButtonClose";
        close.onClick = new Button.ButtonClickedEvent();
        close.onClick.AddListener(Close);
    }

    // Texto que se escribe desde aquí, sin traducción automática: lleva cifras o cambia de mensaje.
    private static TMP_Text CreateLine(TMP_Text template, Transform parent, string name, Vector2 size, float fontSize)
    {
        var text = MenuUiFactory.CreateText(template, parent, name, "upgrades.title", size, fontSize, false);
        MenuUiFactory.RemoveKey(text);
        text.text = "";
        return text;
    }

    public async void Open()
    {
        gameObject.SetActive(true);
        if (NetworkManager.Instance == null || string.IsNullOrEmpty(NetworkManager.Instance.Token))
        {
            CharacterUpgrades.Clear(); // lo de la cuenta anterior no se enseña a un invitado
            SetStatus("upgrades.needLogin");
            return;
        }

        SetStatus("upgrades.loading");
        bool ok = await CharacterUpgrades.LoadAsync();
        if (this == null) return; // la escena pudo cerrarse mientras cargaba
        SetStatus(ok ? null : "upgrades.offline");
    }

    public void Close() => gameObject.SetActive(false);

    private void OnEnable()
    {
        CharacterUpgrades.Changed += Refresh;
        LanguageManager.Changed += Refresh;
        FullVersion.Changed += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        CharacterUpgrades.Changed -= Refresh;
        LanguageManager.Changed -= Refresh;
        FullVersion.Changed -= Refresh;
        confirming = null;
    }

    private UpgradesResponse shown;

    // Al recibir el catálogo se crean las columnas de nuevo; comprar solo refresca los textos.
    private void Refresh()
    {
        if (statusText == null) return;
        if (CharacterUpgrades.Catalog != shown) Build();
        foreach (var row in rows) RefreshRow(row);
        RefreshTexts();
    }

    private void Build()
    {
        foreach (Transform child in window)
            if (child.name.StartsWith("Column_")) Destroy(child.gameObject);
        rows.Clear();
        confirming = null;
        shown = CharacterUpgrades.Catalog;
        if (shown?.upgrades == null) return;
        statusKey = null;

        var characters = new List<string>();
        foreach (var upgrade in shown.upgrades)
            if (!characters.Contains(upgrade.character)) characters.Add(upgrade.character);

        var label = buttonTemplate.GetComponentInChildren<TMP_Text>(true);
        for (int i = 0; i < characters.Count; i++)
        {
            string character = characters[i];
            float x = (i - (characters.Count - 1) / 2f) * ColumnSpacing;

            var column = new GameObject($"Column_{character}", typeof(RectTransform));
            column.transform.SetParent(window, false);
            var rect = (RectTransform)column.transform;
            rect.sizeDelta = new Vector2(ColumnWidth, 640f);
            rect.anchoredPosition = new Vector2(x, -30f);

            // Nombre del personaje: el servidor lo manda en minúscula, como se lee en Orbitronio.
            var name = CreateLine(label, column.transform, "Name", new Vector2(ColumnWidth, 44f), 40f);
            name.text = character;
            name.rectTransform.anchoredPosition = new Vector2(0f, 285f);

            var ship = new GameObject("Ship", typeof(RectTransform)).AddComponent<Image>();
            ship.transform.SetParent(column.transform, false);
            ship.sprite = shipOf(character);
            ship.enabled = ship.sprite != null;
            ship.preserveAspect = true;
            ship.raycastTarget = false;
            ship.rectTransform.sizeDelta = new Vector2(240f, 110f);
            ship.rectTransform.anchoredPosition = new Vector2(0f, 205f);

            var upgrades = CharacterUpgrades.For(character);
            for (int j = 0; j < upgrades.Length; j++)
                rows.Add(BuildRow(label, column.transform, upgrades[j], 105f - j * 185f));
        }
    }

    private Row BuildRow(TMP_Text label, Transform column, UpgradeDto upgrade, float y)
    {
        var row = new Row { Upgrade = upgrade };

        row.StatText = CreateLine(label, column, $"Stat_{upgrade.stat}", new Vector2(ColumnWidth, 40f), 36f);
        row.StatText.rectTransform.anchoredPosition = new Vector2(0f, y);

        row.LevelText = CreateLine(label, column, $"Level_{upgrade.stat}", new Vector2(ColumnWidth, 36f), 32f);
        row.LevelText.rectTransform.anchoredPosition = new Vector2(0f, y - 42f);

        row.Button = MenuUiFactory.CloneButton(buttonTemplate, column, $"Buy_{upgrade.stat}",
            "shop.buy", ButtonSize, 32f, () => OnBuyClicked(row));
        var rect = (RectTransform)row.Button.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, y - 98f);
        row.ActionText = row.Button.GetComponentInChildren<TMP_Text>(true);
        // El precio va dentro del texto: lo escribe RefreshRow y no la traducción automática.
        MenuUiFactory.RemoveKey(row.ActionText);
        return row;
    }

    private void RefreshRow(Row row)
    {
        var upgrade = row.Upgrade;
        // Stat y porcentaje por nivel: letras en Orbitronio, cifras en Roboto.
        row.StatText.text = LanguageManager.Get($"upgrades.{upgrade.stat}") + " " +
            HudNumberFont.WrapAll($"+{upgrade.percentPerLevel}%");
        row.LevelText.text = LanguageManager.Format("upgrades.level",
            HudNumberFont.Wrap(upgrade.level), HudNumberFont.Wrap(upgrade.maxLevel));

        bool maxed = upgrade.level >= upgrade.maxLevel;
        bool locked = !maxed && !CanPlayCharacter(upgrade.character);
        row.Button.interactable = !locked && !maxed && !busy;
        if (maxed) row.ActionText.text = LanguageManager.Get("upgrades.max");
        else if (locked) row.ActionText.text = LanguageManager.Get("shop.locked");
        else if (confirming == row) row.ActionText.text = LanguageManager.Get("shop.confirm");
        else row.ActionText.text = LanguageManager.Format("shop.buy", HudNumberFont.Wrap(upgrade.nextCost));
    }

    // El servidor manda el personaje en minúscula y FullVersion usa el nombre del juego.
    private static bool CanPlayCharacter(string character) =>
        character.Length > 0 &&
        FullVersion.CanPlay(char.ToUpperInvariant(character[0]) + character.Substring(1));

    private async void OnBuyClicked(Row row)
    {
        if (busy) return;
        if (confirming != row)
        {
            confirming = row;
            Refresh();
            return;
        }
        confirming = null;
        busy = true;
        Refresh();
        string code = await CharacterUpgrades.BuyAsync(row.Upgrade);
        busy = false;
        if (this == null) return;

        if (code == null) SetStatus("upgrades.offline");        // falló la red
        else if (code != "") SetStatus(ServerErrorKey(code));   // el servidor lo rechazó
        else SetStatus(null);
        Refresh();
    }

    private string statusKey;

    private void SetStatus(string key)
    {
        statusKey = key;
        RefreshTexts();
    }

    private void RefreshTexts()
    {
        if (statusText != null)
            statusText.text = string.IsNullOrEmpty(statusKey) ? "" : LanguageManager.Get(statusKey);
    }

    // Traduce el código del servidor a una clave de texto; si no está mapeado, usa un genérico.
    private static string ServerErrorKey(string code) =>
        LocalizedTexts.TryGetCodeKey(code, out var key) ? key : "upgrades.error";
}
