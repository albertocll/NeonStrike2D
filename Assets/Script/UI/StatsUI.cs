using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Panel de estadísticas del jugador (issue #111). Botón en la fila de cuenta de Opciones (solo se ve
// con sesión iniciada, como cerrar sesión y borrar cuenta) y ventana creada por código con el estilo
// de Opciones, sin tocar la escena. Los datos acumulados los da el servidor (GET /me/stats); las
// etiquetas van en Orbitronio y las cifras en Roboto con HudNumberFont.
[RequireComponent(typeof(OptionsMenu))]
public class StatsUI : MonoBehaviour
{
    private const string KeyOpen = "stats.open";
    private const string KeyTitle = "stats.title";
    private const string KeyError = "stats.error";
    private const string KeyLoading = "loading.title";
    private const string KeyClose = "common.close";

    private static readonly string[] RowKeys =
    {
        "stats.games", "stats.enemies", "stats.bestWave",
        "stats.bestScore", "stats.playTime", "stats.collectibles"
    };

    private const float TitleFontSize = 40f;
    private const float RowFontSize = 30f;
    private const float StatusFontSize = 26f;
    private static readonly Vector2 ButtonSize = new Vector2(260f, 56f);
    private static readonly Vector2 TitleSize = new Vector2(560f, 50f);
    private static readonly Vector2 RowSize = new Vector2(560f, 44f);
    private static readonly Vector2 LabelSize = new Vector2(380f, 44f);
    private static readonly Vector2 ValueSize = new Vector2(180f, 44f);
    private static readonly Vector2 StatusSize = new Vector2(560f, 36f);
    private static readonly Vector2 CloseButtonSize = new Vector2(240f, 56f);
    private static readonly Color Dim = new Color(0f, 0f, 0f, 1f);

    private GameObject panel;
    private TMP_Text statusText;
    private TMP_Text[] valueTexts;

    private void Start()
    {
        var options = GetComponent<OptionsMenu>();
        Button back = options.backButton;
        if (back == null || options.accountRow == null || options.optionsWindow == null)
        {
            Debug.LogWarning("[StatsUI] Falta el botón de volver, la fila de cuenta o la ventana de opciones; no se crea el botón de estadísticas.");
            enabled = false;
            return;
        }

        var button = MenuUiFactory.CloneButton(back, options.accountRow, "StatsButton", KeyOpen,
            ButtonSize, OptionsMenu.AccountFontSize, OpenPanel);
        // Entre cerrar sesión y borrar cuenta, si ya están creados.
        if (options.accountRow.childCount > 1) button.transform.SetSiblingIndex(1);
        // Con este botón la fila suma 940: se ensancha para no salirse de la ventana.
        options.FitAccountRow();

        BuildPanel(options.optionsWindow.transform, back);
    }

    // Fondo oscuro a pantalla completa con una ventana centrada que copia la imagen de Opciones,
    // igual que el diálogo de borrar cuenta.
    private void BuildPanel(Transform parent, Button back)
    {
        panel = new GameObject("StatsPanel", typeof(RectTransform), typeof(Image));
        var dimRect = (RectTransform)panel.transform;
        dimRect.SetParent(parent, false);
        MenuUiFactory.Stretch(dimRect);
        panel.GetComponent<Image>().color = Dim;

        var window = new GameObject("Window", typeof(RectTransform));
        var windowRect = (RectTransform)window.transform;
        windowRect.SetParent(dimRect, false);
        windowRect.anchorMin = windowRect.anchorMax = windowRect.pivot = new Vector2(0.5f, 0.5f);

        var background = new GameObject("Fondo", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        var backgroundRect = (RectTransform)background.transform;
        backgroundRect.SetParent(windowRect, false);
        MenuUiFactory.Stretch(backgroundRect);
        background.GetComponent<LayoutElement>().ignoreLayout = true;
        var windowImage = background.GetComponent<Image>();
        var optionsImage = OptionsMenu.WindowBackground(back.transform.parent);
        if (optionsImage != null)
        {
            windowImage.sprite = optionsImage.sprite;
            windowImage.type = optionsImage.type;
            windowImage.color = optionsImage.color;
            windowImage.pixelsPerUnitMultiplier = optionsImage.pixelsPerUnitMultiplier;
        }
        else
        {
            windowImage.color = new Color(0.03f, 0.04f, 0.06f, 1f);
        }

        var column = window.AddComponent<VerticalLayoutGroup>();
        column.padding = new RectOffset(40, 40, 40, 40);
        column.spacing = 16f;
        column.childAlignment = TextAnchor.MiddleCenter;
        column.childControlWidth = column.childControlHeight = false;
        column.childForceExpandWidth = column.childForceExpandHeight = false;
        var fitter = window.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var labelTemplate = back.GetComponentInChildren<TMP_Text>(true);
        MenuUiFactory.CreateText(labelTemplate, windowRect, "Title", KeyTitle, TitleSize, TitleFontSize, false);

        valueTexts = new TMP_Text[RowKeys.Length];
        for (int i = 0; i < RowKeys.Length; i++)
        {
            var row = MenuUiFactory.CreateGroup(windowRect, "Row" + i, RowSize, true, 0f);
            var label = MenuUiFactory.CreateText(labelTemplate, row, "Label", RowKeys[i], LabelSize, RowFontSize, false);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            var value = MenuUiFactory.CreateText(labelTemplate, row, "Value", "", ValueSize, RowFontSize, false);
            MenuUiFactory.RemoveKey(value); // la cifra la escribe este script, en Roboto
            value.alignment = TextAlignmentOptions.MidlineRight;
            value.text = "";
            valueTexts[i] = value;
        }

        statusText = MenuUiFactory.CreateText(labelTemplate, windowRect, "Status", KeyLoading, StatusSize, StatusFontSize, false);

        MenuUiFactory.CloneButton(back, windowRect, "CloseButton", KeyClose,
            CloseButtonSize, OptionsMenu.AccountFontSize, ClosePanel);

        panel.SetActive(false);
    }

    private async void OpenPanel()
    {
        panel.SetActive(true);
        panel.transform.SetAsLastSibling();
        MenuUiFactory.SetKey(statusText, KeyLoading);
        foreach (var value in valueTexts) value.text = "";

        PlayerStatsResponse stats = ApiManager.Instance != null
            ? await ApiManager.Instance.GetPlayerStatsAsync()
            : null;
        if (panel == null) return; // la escena cambió mientras cargaba

        if (stats == null)
        {
            MenuUiFactory.SetKey(statusText, KeyError);
            return;
        }

        MenuUiFactory.RemoveKey(statusText);
        statusText.text = "";
        valueTexts[0].text = HudNumberFont.Wrap(stats.gamesPlayed);
        valueTexts[1].text = HudNumberFont.Wrap(stats.enemiesKilled);
        valueTexts[2].text = HudNumberFont.Wrap(stats.bestWave);
        valueTexts[3].text = HudNumberFont.Wrap(stats.bestScore);
        valueTexts[4].text = HudNumberFont.WrapAll(FormatPlayTime(stats.playTimeSeconds));
        valueTexts[5].text = HudNumberFont.Wrap(stats.collectiblesCollected);
    }

    private void ClosePanel() => panel.SetActive(false);

    // Tiempo total jugado en hh:mm (las horas pueden pasar de 99).
    public static string FormatPlayTime(int totalSeconds)
    {
        if (totalSeconds < 0) totalSeconds = 0;
        return $"{totalSeconds / 3600:00}:{totalSeconds % 3600 / 60:00}";
    }
}
