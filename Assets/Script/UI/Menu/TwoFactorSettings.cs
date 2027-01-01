using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Ajuste de verificación en dos pasos (issue #200) en Opciones, creado por código como el botón
// de borrar cuenta: botón en la fila de cuenta (solo con sesión) y ventana con el estado actual,
// un campo de contraseña y el botón de activar/desactivar. El servidor exige la contraseña en
// los dos casos (PUT /me/two-factor).
[RequireComponent(typeof(OptionsMenu))]
public class TwoFactorSettings : MonoBehaviour
{
    private const string KeyButton = "options.twoFactor";
    private const string KeyTitle = "twoFactor.title";
    private const string KeyBody = "twoFactor.settings";
    private const string KeyEnable = "twoFactor.enable";
    private const string KeyDisable = "twoFactor.disable";
    private const string KeyCancel = "delete.cancel";

    private const float TitleFontSize = 40f;
    private const float BodyFontSize = 26f;
    private static readonly Vector2 TextSize = new Vector2(560f, 50f);
    private static readonly Vector2 BodySize = new Vector2(560f, 110f);
    private static readonly Vector2 InputSize = new Vector2(480f, 56f);
    private static readonly Vector2 DialogButtonSize = new Vector2(240f, 56f);
    private static readonly Color Dim = new Color(0f, 0f, 0f, 1f);

    private GameObject dialog;
    private TMP_Text bodyText;
    private TMP_InputField passwordInput;
    private Button cancelButton;
    private Button toggleButton;
    private bool twoFactorOn;
    private bool stateKnown;
    private bool busy;

    private void Start()
    {
        var options = GetComponent<OptionsMenu>();
        Button back = options.backButton;
        if (back == null || options.accountRow == null || options.optionsWindow == null)
        {
            Debug.LogWarning("[TwoFactorSettings] Falta el botón de volver, la fila de cuenta o la ventana; no se crea el ajuste 2FA.");
            enabled = false;
            return;
        }

        MenuUiFactory.CloneButton(back, options.accountRow, "TwoFactorButton", KeyButton,
            OptionsMenu.AccountButtonSize, OptionsMenu.AccountFontSize, OpenDialog);

        BuildDialog(options.optionsWindow.transform, back);
    }

    // Fondo oscuro a pantalla completa con una ventana centrada, como la de borrar cuenta.
    private void BuildDialog(Transform panel, Button back)
    {
        dialog = new GameObject("TwoFactorDialog", typeof(RectTransform), typeof(Image));
        var dimRect = (RectTransform)dialog.transform;
        dimRect.SetParent(panel, false);
        MenuUiFactory.Stretch(dimRect);
        dialog.GetComponent<Image>().color = Dim;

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
        column.spacing = 24f;
        column.childAlignment = TextAnchor.MiddleCenter;
        column.childControlWidth = column.childControlHeight = false;
        column.childForceExpandWidth = column.childForceExpandHeight = false;
        var fitter = window.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var labelTemplate = back.GetComponentInChildren<TMP_Text>(true);
        MenuUiFactory.CreateText(labelTemplate, windowRect, "Title", KeyTitle, TextSize, TitleFontSize, false);
        bodyText = MenuUiFactory.CreateText(labelTemplate, windowRect, "Body", KeyBody, BodySize, BodyFontSize, true);

        passwordInput = ClonePasswordInput(windowRect);

        var row = MenuUiFactory.CreateGroup(windowRect, "Buttons", new Vector2(TextSize.x, DialogButtonSize.y), true, 40f);
        cancelButton = MenuUiFactory.CloneButton(back, row, "CancelButton", KeyCancel, DialogButtonSize, OptionsMenu.AccountFontSize, CloseDialog);
        toggleButton = MenuUiFactory.CloneButton(back, row, "ToggleTwoFactorButton", KeyEnable, DialogButtonSize, OptionsMenu.AccountFontSize, OnToggleClicked);

        dialog.SetActive(false);
    }

    // Campo de contraseña copiado de uno de la escena (login/registro), con su estilo.
    private TMP_InputField ClonePasswordInput(RectTransform parent)
    {
        TMP_InputField template = null;
        foreach (var candidate in FindObjectsByType<TMP_InputField>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (candidate.name.Trim() == "InputPassword") { template = candidate; break; }
            if (template == null) template = candidate;
        }
        if (template == null)
        {
            Debug.LogWarning("[TwoFactorSettings] No hay campo de texto en la escena que copiar para la contraseña.");
            return null;
        }

        var input = Instantiate(template, parent);
        input.name = "InputTwoFactorPassword";
        input.gameObject.SetActive(true);
        var rect = (RectTransform)input.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = InputSize;

        input.text = "";
        input.contentType = TMP_InputField.ContentType.Password;
        input.characterLimit = PasswordRecoveryUI.PasswordMaxLength;
        input.onValidateInput = null;
        input.onValueChanged = new TMP_InputField.OnChangeEvent();
        input.onEndEdit = new TMP_InputField.SubmitEvent();
        if (input.placeholder != null) MenuUiFactory.SetKey(input.placeholder, "placeholder.password");
        if (input.TryGetComponent(out TextEntryField entry)) entry.LabelKey = "login.passwordLabel";
        return input;
    }

    private async void OpenDialog()
    {
        if (dialog == null) return;
        if (passwordInput != null) passwordInput.text = "";
        stateKnown = false;
        SetBodyKey(KeyBody);
        RefreshToggleLabel();
        SetDialogInteractable(false);
        dialog.SetActive(true);
        dialog.transform.SetAsLastSibling();

        // El estado real lo dice el servidor (/me), no una copia local.
        try
        {
            var (me, _) = await ApiManager.Instance.GetMeAsync(NetworkManager.Instance.Token);
            if (this == null || dialog == null || !dialog.activeSelf) return;
            if (me == null)
            {
                SetBodyText(LanguageManager.Get("msg.connectError"));
                return;
            }
            twoFactorOn = me.twoFactorEnabled;
            stateKnown = true;
            SetBodyKey(twoFactorOn ? "twoFactor.on" : "twoFactor.off");
            RefreshToggleLabel();
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[TwoFactorSettings] No se pudo leer el estado 2FA: {e.GetType().Name}: {e.Message}");
            if (this != null) SetBodyText(LanguageManager.Get("msg.connectError"));
        }
        finally
        {
            if (this != null) SetDialogInteractable(true);
        }
    }

    private void CloseDialog()
    {
        if (!busy) dialog.SetActive(false);
    }

    private async void OnToggleClicked()
    {
        if (busy || !stateKnown) return;
        string password = passwordInput != null ? passwordInput.text : "";
        if (string.IsNullOrEmpty(password))
        {
            SetBodyText(LanguageManager.Get("msg.fillFields"));
            return;
        }

        busy = true;
        SetDialogInteractable(false);
        try
        {
            var response = await ApiManager.Instance.SetTwoFactorAsync(!twoFactorOn, password);
            if (this == null) return;
            if (response == null)
            {
                SetBodyText(LanguageManager.Get("msg.connectError"));
                return;
            }
            if (!response.success)
            {
                SetBodyText(LanguageManager.ServerError(response.code, response.message, "twoFactor.error"));
                return;
            }
            twoFactorOn = response.twoFactorEnabled;
            // El cambio revoca el token anterior en todos los dispositivos; este sigue dentro
            // con el nuevo que devuelve el servidor (issue #200).
            if (!string.IsNullOrEmpty(response.token))
            {
                LoginUI.UpdateRememberedToken(response.token);
                await NetworkManager.Instance.ApplyTokenChangeAsync(response.token);
                if (this == null) return;
            }
            if (passwordInput != null) passwordInput.text = "";
            SetBodyKey(twoFactorOn ? "twoFactor.on" : "twoFactor.off");
            RefreshToggleLabel();
        }
        catch (Exception e)
        {
            Debug.LogError($"[TwoFactorSettings] Error al cambiar el 2FA: {e.GetType().Name}: {e.Message}");
            if (this != null) SetBodyText(LanguageManager.Get("msg.connectError"));
        }
        finally
        {
            busy = false;
            if (this != null) SetDialogInteractable(true);
        }
    }

    private void RefreshToggleLabel()
    {
        if (toggleButton == null) return;
        MenuUiFactory.SetKey(toggleButton.GetComponentInChildren<TMP_Text>(true), twoFactorOn ? KeyDisable : KeyEnable);
    }

    private void SetBodyKey(string key)
    {
        if (bodyText != null) MenuUiFactory.SetKey(bodyText, key);
    }

    private void SetBodyText(string message)
    {
        if (bodyText == null) return;
        MenuUiFactory.RemoveKey(bodyText);
        bodyText.text = message;
    }

    private void SetDialogInteractable(bool on)
    {
        if (cancelButton != null) cancelButton.interactable = on;
        if (toggleButton != null) toggleButton.interactable = on && stateKnown;
        if (passwordInput != null) passwordInput.interactable = on;
    }
}
