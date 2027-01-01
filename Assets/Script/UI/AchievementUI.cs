using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Panel de logros desde el menú principal (issue #112), creado por código sin tocar la escena:
// botón «logros» junto a Opciones y ventana con los siete logros, su icono, nombre, descripción
// y progreso. Título, botón y estado en Orbitronio; nombres, descripciones y cifras en Roboto.
[RequireComponent(typeof(MenuManager))]
public class AchievementUI : MonoBehaviour
{
    private const float TitleFontSize = 48f;
    private const float StatusFontSize = 28f;
    private static readonly Vector2 WindowSize = new Vector2(1120f, 900f);
    private static readonly Vector2 RowSize = new Vector2(1020f, 84f);
    private const float RowSpacing = 8f;

    private class Row
    {
        public AchievementDefinition Definition;
        public Image Background;
        public Image Icon;
        public TMP_Text Name;
        public TMP_Text Description;
        public TMP_Text Progress;
    }

    private readonly List<Row> rows = new List<Row>();
    private MenuManager menuManager;
    private GameObject panel;
    private TMP_Text statusText;
    private bool loading;
    private bool loadFailed;

    private static bool HasSession =>
        NetworkManager.Instance != null && !string.IsNullOrEmpty(NetworkManager.Instance.Token);

    private void OnEnable() => LanguageManager.Changed += Refresh;
    private void OnDisable() => LanguageManager.Changed -= Refresh;

    private void Start()
    {
        menuManager = GetComponent<MenuManager>();

        var mainContent = GameObject.Find("MainContent");
        var optionsButton = mainContent != null
            ? FindButton(mainContent.transform, "ButtonOptions")
            : null;
        if (mainContent == null || optionsButton == null)
        {
            Debug.LogWarning("[AchievementUI] Falta MainContent o ButtonOptions; no se crea el botón de logros.");
            enabled = false;
            return;
        }

        CreateButton(optionsButton);
        BuildPanel(mainContent.transform.parent, optionsButton);
        menuManager.AddPanel(panel);
        panel.SetActive(false);
        Refresh();
    }

    private static Button FindButton(Transform root, string buttonName)
    {
        foreach (var button in root.GetComponentsInChildren<Button>(true))
            if (button.name == buttonName) return button;
        return null;
    }

    // Botón clonado del de Opciones. El menú principal coloca sus botones a mano (sin layout):
    // jugar e invitado en el centro y salir/acerca de/opciones abajo, así que «logros» va en
    // el hueco libre entre invitado y la fila de abajo.
    private void CreateButton(Button template)
    {
        var label = template.GetComponentInChildren<TMP_Text>(true);
        var button = MenuUiFactory.CloneButton(template, template.transform.parent, "ButtonAchievements",
            "achievements.title", ((RectTransform)template.transform).sizeDelta,
            label != null ? label.fontSize : 36f, Open);
        ((RectTransform)button.transform).anchoredPosition = new Vector2(0f, -160f);
    }

    private void BuildPanel(Transform canvas, Button template)
    {
        panel = new GameObject("AchievementsPanel", typeof(RectTransform), typeof(Image));
        var dimRect = (RectTransform)panel.transform;
        dimRect.SetParent(canvas, false);
        MenuUiFactory.Stretch(dimRect);
        panel.GetComponent<Image>().color = AchievementUiStyle.Dim;

        var window = new GameObject("Window", typeof(RectTransform), typeof(Image));
        var windowRect = (RectTransform)window.transform;
        windowRect.SetParent(dimRect, false);
        AchievementUiStyle.Place(windowRect, new Vector2(0.5f, 0.5f), Vector2.zero, WindowSize);
        CopyWindowBackground(window.GetComponent<Image>());

        var labelTemplate = template.GetComponentInChildren<TMP_Text>(true);
        var title = MenuUiFactory.CreateText(labelTemplate, windowRect, "Title", "achievements.title",
            new Vector2(700f, 64f), TitleFontSize, false);
        AchievementUiStyle.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -52f),
            new Vector2(700f, 64f));

        float rowsTop = -104f;
        for (int i = 0; i < AchievementManager.All.Count; i++)
        {
            float centerY = rowsTop - RowSize.y / 2f - i * (RowSize.y + RowSpacing);
            rows.Add(BuildRow(windowRect, AchievementManager.All[i], centerY));
        }

        statusText = MenuUiFactory.CreateText(labelTemplate, windowRect, "Status", "achievements.loading",
            new Vector2(900f, 40f), StatusFontSize, false);
        AchievementUiStyle.Place(statusText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 104f),
            new Vector2(900f, 40f));

        var close = MenuUiFactory.CloneButton(template, windowRect, "CloseButton", "common.close",
            new Vector2(300f, 60f), 32f, Close);
        AchievementUiStyle.Place((RectTransform)close.transform, new Vector2(0.5f, 0f),
            new Vector2(0f, 48f), new Vector2(300f, 60f));
    }

    // Fondo copiado de la ventana de Opciones, como el diálogo de borrar cuenta.
    private static void CopyWindowBackground(Image windowImage)
    {
        var options = FindFirstObjectByType<OptionsMenu>(FindObjectsInactive.Include);
        var optionsImage = options != null && options.optionsWindow != null
            ? OptionsMenu.WindowBackground(options.optionsWindow.transform)
            : null;
        if (optionsImage == null)
        {
            windowImage.color = AchievementUiStyle.Window;
            return;
        }
        windowImage.sprite = optionsImage.sprite;
        windowImage.type = optionsImage.type;
        windowImage.color = optionsImage.color;
        windowImage.pixelsPerUnitMultiplier = optionsImage.pixelsPerUnitMultiplier;
    }

    private static Row BuildRow(Transform window, AchievementDefinition definition, float centerY)
    {
        var rowObject = new GameObject("Achievement_" + definition.Id, typeof(RectTransform), typeof(Image));
        var rowRect = (RectTransform)rowObject.transform;
        rowRect.SetParent(window, false);
        AchievementUiStyle.Place(rowRect, new Vector2(0.5f, 1f), new Vector2(0f, centerY), RowSize);

        var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconObject.transform.SetParent(rowRect, false);
        var icon = iconObject.GetComponent<Image>();
        icon.raycastTarget = false;
        AchievementUiStyle.Place(icon.rectTransform, new Vector2(0f, 0.5f),
            new Vector2(58f, 0f), new Vector2(72f, 72f));

        var name = AchievementUiStyle.CreateRobotoLabel(rowRect, "Name", 36f, Color.white);
        AchievementUiStyle.Place(name.rectTransform, new Vector2(0f, 0.5f),
            new Vector2(460f, 20f), new Vector2(660f, 42f));

        var description = AchievementUiStyle.CreateRobotoLabel(rowRect, "Description", 27f,
            AchievementUiStyle.TextMuted);
        AchievementUiStyle.Place(description.rectTransform, new Vector2(0f, 0.5f),
            new Vector2(460f, -22f), new Vector2(660f, 34f));

        var progress = AchievementUiStyle.CreateRobotoLabel(rowRect, "Progress", 34f, Color.white,
            TextAlignmentOptions.MidlineRight);
        AchievementUiStyle.Place(progress.rectTransform, new Vector2(1f, 0.5f),
            new Vector2(-110f, 0f), new Vector2(190f, 44f));

        return new Row
        {
            Definition = definition,
            Background = rowObject.GetComponent<Image>(),
            Icon = icon,
            Name = name,
            Description = description,
            Progress = progress,
        };
    }

    private async void Open()
    {
        menuManager.AbrirPanel(panel);
        Refresh();
        if (!HasSession || loading) return;

        loading = true;
        loadFailed = false;
        Refresh();
        try
        {
            loadFailed = !await AchievementManager.LoadAsync();
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[AchievementUI] Error cargando logros: {e.Message}");
            loadFailed = true;
        }
        loading = false;
        if (this != null) Refresh();
    }

    private void Close() => menuManager.CerrarPaneles();

    private void Refresh()
    {
        if (panel == null) return;

        foreach (var row in rows)
        {
            bool unlocked = HasSession && AchievementManager.IsUnlocked(row.Definition.Id);
            row.Icon.sprite = AchievementIcon.SpriteFor(row.Definition, unlocked);
            row.Name.text = LanguageManager.Get(row.Definition.NameKey);
            row.Name.color = unlocked ? Color.white : AchievementUiStyle.TextLocked;
            row.Description.text = LanguageManager.Get(row.Definition.DescriptionKey);
            row.Progress.text = HasSession
                ? AchievementManager.ProgressText(row.Definition)
                : AchievementManager.FormatProgress(0, row.Definition.Target);
            row.Progress.color = unlocked ? row.Definition.Color : AchievementUiStyle.TextLocked;

            Color background = unlocked ? row.Definition.Color : Color.white;
            background.a = unlocked ? 0.14f : 0.04f;
            row.Background.color = background;
        }

        if (!HasSession) MenuUiFactory.SetKey(statusText, "achievements.needLogin");
        else if (loading) MenuUiFactory.SetKey(statusText, "achievements.loading");
        else if (loadFailed) MenuUiFactory.SetKey(statusText, "achievements.error");
        else MenuUiFactory.RemoveKey(statusText);
        if (HasSession && !loading && !loadFailed) statusText.text = "";
        statusText.gameObject.SetActive(!HasSession || loading || loadFailed);
    }
}
