using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Pantalla de perfil editable (issue #110), creada por código desde el menú principal: cambiar
// el nombre de usuario, elegir avatar entre las 8 opciones del catálogo y ver las mejores
// marcas. Todo se guarda en el servidor con PUT /profile; el botón de acceso solo sale con
// sesión iniciada y va en la esquina superior izquierda, lejos de la fila de Opciones.
public class ProfileUI : MonoBehaviour
{
    private static readonly Vector2 WindowSize = new(1560f, 920f);
    private static readonly Vector2 CellSize = new(340f, 200f);
    private static readonly Color CellColor = new(0.04f, 0.08f, 0.16f, 0.9f);
    private static readonly Color CellSelectedColor = new(0.05f, 0.25f, 0.35f, 0.95f);
    private static readonly Color Cyan = new(0f, 0.898f, 1f, 1f);

    private MenuManager menu;
    private GameObject panel;
    private GameObject profileButton;
    private TMP_InputField input;
    private TMP_Text feedback;
    private TMP_Text statsText;
    private Button saveButton;

    private readonly Dictionary<string, Image> cells = new();
    private string selectedAvatar = AvatarCatalog.Default;
    private int bestWave;
    private int bestScore;
    private bool loaded;
    private bool busy;
    private string feedbackKey;
    private string feedbackText;

    // Lo monta MenuManager al arrancar: mainContent da el lienzo y las plantillas de la escena.
    public void Build(MenuManager menuManager, GameObject mainContent)
    {
        if (menuManager == null || mainContent == null || panel != null) return;
        menu = menuManager;
        Transform canvas = mainContent.transform.parent;

        var optionsButton = canvas.Find("MainContent/ButtonOptions")?.GetComponent<Button>();
        var inputTemplate = canvas.Find("PanelRegister/InputUsername")?.GetComponent<TMP_InputField>();
        var feedbackTemplate = canvas.Find("PanelRegister/TextFeedbackRegister")?.GetComponent<TMP_Text>();
        var optionsWindow = canvas.Find("OptionsPanel/OptionsWindow");
        if (optionsButton == null || inputTemplate == null || optionsWindow == null)
        {
            Debug.LogWarning("[ProfileUI] Faltan plantillas del menú; no se crea el perfil.");
            return;
        }

        BuildAccessButton(optionsButton, mainContent.transform);
        BuildPanel(canvas, optionsButton, inputTemplate, feedbackTemplate, optionsWindow);
        LanguageManager.Changed += RefreshTexts;
    }

    private void OnDestroy() => LanguageManager.Changed -= RefreshTexts;

    private void Update()
    {
        // La sesión recordada se restaura en segundo plano: el acceso aparece cuando hay sesión.
        if (profileButton == null) return;
        bool hasSession = NetworkManager.Instance != null && !string.IsNullOrEmpty(NetworkManager.Instance.Token);
        if (profileButton.activeSelf != hasSession) profileButton.SetActive(hasSession);
    }

    private void BuildAccessButton(Button template, Transform mainContent)
    {
        var button = MenuUiFactory.CloneButton(template, mainContent, "ButtonProfile", "menu.profile",
            new Vector2(230f, 64f), 30f, Open);
        var rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(40f, -40f);
        profileButton = button.gameObject;
        profileButton.SetActive(false);
    }

    private void BuildPanel(Transform canvas, Button buttonTemplate, TMP_InputField inputTemplate,
        TMP_Text feedbackTemplate, Transform optionsWindow)
    {
        panel = new GameObject("PanelProfile", typeof(RectTransform));
        panel.SetActive(false);
        panel.transform.SetParent(canvas, false);
        MenuUiFactory.Stretch((RectTransform)panel.transform);
        var shade = panel.AddComponent<Image>();
        shade.color = new Color(0f, 0f, 0f, 0.8f);
        menu.AddPanel(panel);

        var background = OptionsMenu.WindowBackground(optionsWindow);
        var window = new GameObject("Window", typeof(RectTransform)).AddComponent<Image>();
        window.transform.SetParent(panel.transform, false);
        window.sprite = background.sprite;
        window.type = background.type;
        window.color = background.color;
        window.pixelsPerUnitMultiplier = background.pixelsPerUnitMultiplier;
        window.rectTransform.sizeDelta = WindowSize;

        var label = buttonTemplate.GetComponentInChildren<TMP_Text>(true);
        var title = MenuUiFactory.CreateText(label, window.transform, "Title", "profile.title",
            new Vector2(900f, 70f), 58f, false);
        title.rectTransform.anchoredPosition = new Vector2(0f, 398f);

        statsText = CreateLine(label, window.transform, "Stats", new Vector2(1400f, 44f), 34f);
        statsText.rectTransform.anchoredPosition = new Vector2(0f, 332f);

        BuildAvatarGrid(window.transform, label);

        var nameLabel = MenuUiFactory.CreateText(label, window.transform, "NameLabel",
            "register.usernameLabel", new Vector2(620f, 36f), 30f, false);
        nameLabel.alignment = TextAlignmentOptions.MidlineLeft;
        nameLabel.rectTransform.anchoredPosition = new Vector2(0f, -168f);

        input = Instantiate(inputTemplate, window.transform);
        input.name = "InputProfileUsername";
        var inputRect = (RectTransform)input.transform;
        inputRect.anchorMin = inputRect.anchorMax = inputRect.pivot = new Vector2(0.5f, 0.5f);
        inputRect.sizeDelta = new Vector2(620f, 72f);
        inputRect.anchoredPosition = new Vector2(0f, -228f);
        LoginUI.LimitToUsername(input);

        feedback = feedbackTemplate != null
            ? Instantiate(feedbackTemplate, window.transform)
            : CreateLine(label, window.transform, "Feedback", new Vector2(1200f, 44f), 30f);
        feedback.name = "TextFeedbackProfile";
        MenuUiFactory.RemoveKey(feedback);
        feedback.raycastTarget = false;
        var feedbackRect = feedback.rectTransform;
        feedbackRect.anchorMin = feedbackRect.anchorMax = feedbackRect.pivot = new Vector2(0.5f, 0.5f);
        feedbackRect.sizeDelta = new Vector2(1200f, 44f);
        feedbackRect.anchoredPosition = new Vector2(0f, -298f);
        feedback.text = "";

        saveButton = MenuUiFactory.CloneButton(buttonTemplate, window.transform, "ButtonSaveProfile",
            "profile.save", new Vector2(320f, 68f), 32f, Save);
        Place(saveButton, new Vector2(180f, -388f));

        var back = MenuUiFactory.CloneButton(buttonTemplate, window.transform, "ButtonBackProfile",
            "common.back", new Vector2(320f, 68f), 32f, () => menu.CerrarPaneles());
        Place(back, new Vector2(-180f, -388f));
    }

    private static void Place(Button button, Vector2 position)
    {
        var rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
    }

    // Texto que se escribe desde aquí, sin traducción automática: lleva cifras o cambia de mensaje.
    private static TMP_Text CreateLine(TMP_Text template, Transform parent, string name, Vector2 size, float fontSize)
    {
        var text = MenuUiFactory.CreateText(template, parent, name, "profile.title", size, fontSize, false);
        MenuUiFactory.RemoveKey(text);
        text.text = "";
        return text;
    }

    private void BuildAvatarGrid(Transform window, TMP_Text label)
    {
        var grid = new GameObject("AvatarGrid", typeof(RectTransform)).GetComponent<RectTransform>();
        grid.SetParent(window, false);
        grid.anchoredPosition = new Vector2(0f, 92f);
        grid.sizeDelta = new Vector2(4f * CellSize.x + 3f * 24f, 2f * CellSize.y + 24f);
        var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
        layout.cellSize = CellSize;
        layout.spacing = new Vector2(24f, 24f);
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.startAxis = GridLayoutGroup.Axis.Vertical; // las dos variantes de cada nave, en columna
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = 4;

        foreach (string avatarId in AvatarCatalog.Ids)
        {
            var cell = new GameObject($"Avatar_{avatarId}", typeof(RectTransform)).AddComponent<Image>();
            cell.transform.SetParent(grid, false);
            cell.color = CellColor;
            var outline = cell.gameObject.AddComponent<Outline>();
            outline.effectColor = Cyan;
            outline.effectDistance = new Vector2(4f, -4f);
            outline.enabled = false;

            var button = cell.gameObject.AddComponent<Button>();
            button.targetGraphic = cell;
            string captured = avatarId;
            button.onClick.AddListener(() => Select(captured));

            var preview = new GameObject("Preview", typeof(RectTransform)).AddComponent<Image>();
            preview.transform.SetParent(cell.transform, false);
            preview.raycastTarget = false;
            preview.rectTransform.sizeDelta = new Vector2(280f, 135f);
            preview.rectTransform.anchoredPosition = new Vector2(0f, 24f);
            AvatarCatalog.Apply(preview, avatarId);

            var name = MenuUiFactory.CreateText(label, cell.transform, "Name", $"avatar.{avatarId}",
                new Vector2(CellSize.x, 36f), 30f, false);
            name.rectTransform.anchoredPosition = new Vector2(0f, -74f);

            cells[avatarId] = cell;
        }
        RefreshSelection();
    }

    private void Select(string avatarId)
    {
        selectedAvatar = avatarId;
        RefreshSelection();
    }

    private void RefreshSelection()
    {
        foreach (var pair in cells)
        {
            bool selected = pair.Key == selectedAvatar;
            pair.Value.color = selected ? CellSelectedColor : CellColor;
            var outline = pair.Value.GetComponent<Outline>();
            if (outline != null) outline.enabled = selected;
        }
    }

    private async void Open()
    {
        menu.AbrirPanel(panel);
        loaded = false;
        saveButton.interactable = false;
        input.text = GameData.Username ?? "";
        SetFeedback("profile.loading");
        try
        {
            var profile = await ApiManager.Instance.GetProfileAsync();
            if (this == null) return;
            if (profile == null || !profile.success)
            {
                SetFeedback(null, LanguageManager.ServerError(profile?.code, profile?.message, "msg.connectError"));
                return;
            }
            Apply(profile);
            loaded = true;
            saveButton.interactable = true;
            SetFeedback(null);
        }
        catch (Exception e)
        {
            Debug.LogError($"[ProfileUI] Error al cargar el perfil: {e.GetType().Name}: {e.Message}");
            if (this != null) SetFeedback("msg.connectError");
        }
    }

    private async void Save()
    {
        if (busy || !loaded) return;
        string username = input.text.Trim();
        if (!LoginUI.IsValidUsername(username))
        {
            SetFeedback("msg.usernameRule");
            return;
        }

        busy = true;
        saveButton.interactable = false;
        SetFeedback("username.saving");
        try
        {
            var profile = await ApiManager.Instance.UpdateProfileAsync(username, selectedAvatar);
            if (this == null) return;
            if (profile == null || !profile.success)
            {
                SetFeedback(null, LanguageManager.ServerError(profile?.code, profile?.message, "profile.error"));
                return;
            }

            // El nombre va dentro del token: se estrena el nuevo y se actualiza el recordado,
            // para que la sesión guardada no restaure el nombre viejo.
            if (!string.IsNullOrEmpty(profile.token))
            {
                await NetworkManager.Instance.ApplyUsernameChangeAsync(profile.username, profile.token);
                LoginUI.RefreshRememberedToken(profile.token);
            }
            GameData.Username = profile.username;
            Apply(profile);
            SetFeedback("profile.saved");
        }
        catch (Exception e)
        {
            Debug.LogError($"[ProfileUI] Error al guardar el perfil: {e.GetType().Name}: {e.Message}");
            if (this != null) SetFeedback("msg.connectError");
        }
        finally
        {
            busy = false;
            if (this != null && saveButton != null) saveButton.interactable = loaded;
        }
    }

    private void Apply(ProfileResponse profile)
    {
        input.text = profile.username;
        selectedAvatar = AvatarCatalog.IsValid(profile.avatarId) ? profile.avatarId : AvatarCatalog.Default;
        bestWave = profile.bestWave;
        bestScore = profile.bestScore;
        RefreshSelection();
        RefreshTexts();
    }

    private void SetFeedback(string key, string text = null)
    {
        feedbackKey = key;
        feedbackText = text;
        RefreshTexts();
    }

    private void RefreshTexts()
    {
        if (statsText != null)
            statsText.text = LanguageManager.Format("profile.stats",
                HudNumberFont.Wrap(bestWave), HudNumberFont.Wrap(bestScore));
        if (feedback != null)
            feedback.text = feedbackText ?? (string.IsNullOrEmpty(feedbackKey) ? "" : LanguageManager.Get(feedbackKey));
    }
}
