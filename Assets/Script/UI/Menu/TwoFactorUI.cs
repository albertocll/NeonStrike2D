using System;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Panel del código 2FA (issue #200). Lo crea LoginUI al arrancar: es una copia del panel de
// registro, como los de recuperación de contraseña, con un solo campo para el código de 6
// dígitos que el servidor envía por correo tras la contraseña correcta. Al verificarlo, el
// servidor devuelve el token y LoginUI termina el login como siempre.
public class TwoFactorUI : MonoBehaviour
{
    private MenuManager menu;
    private Func<LoginResponse, Task> onVerified;

    private GameObject panel;
    private TMP_InputField codeInput;
    private Button verifyButton;
    private TMP_Text feedback;

    private string pendingEmail = "";
    private bool busy;

    public void Build(MenuManager menuManager, GameObject registerPanel, Func<LoginResponse, Task> verified)
    {
        menu = menuManager;
        onVerified = verified;

        panel = Instantiate(registerPanel, registerPanel.transform.parent);
        panel.name = "PanelTwoFactor";
        panel.SetActive(false);
        panel.transform.SetSiblingIndex(registerPanel.transform.GetSiblingIndex() + 1);
        menu.AddPanel(panel);

        SetKey(panel, "TextTitle", "twoFactor.title");
        SetKey(panel, "TextHaveAccount", "reset.noCode");
        Hide(panel, "InputEmail");
        Hide(panel, "TextLabelEmail");
        Hide(panel, "InputPassword");
        Hide(panel, "TextLabelPassword");

        codeInput = SetupCodeInput(panel);
        feedback = Find<TMP_Text>(panel, "TextFeedbackRegister");

        verifyButton = SetupButton(panel, "ButtonRegister", "twoFactor.confirm", OnVerifyClicked);
        // "¿No te ha llegado?" + volver: de vuelta al login para pedir otro código con la contraseña.
        SetupButton(panel, "ButtonGoToLogin", "common.back", () => menu.AbrirLogin());
        SetupButton(panel, "ButtonClose", null, menu.CerrarPaneles); // la x es un icono, sin texto
    }

    // Clave del texto de error, o null si el código vale para enviarlo (también lo usan las pruebas).
    public static string ValidateCode(string code)
    {
        if (string.IsNullOrEmpty(code)) return "msg.fillFields";
        if (!PasswordRecoveryUI.IsWellFormedCode(code)) return "reset.codeRule";
        return null;
    }

    public void Show(string email)
    {
        pendingEmail = email ?? "";
        if (codeInput != null) codeInput.text = "";
        SetFeedback(LanguageManager.Get("twoFactor.sent"));
        menu.AbrirPanel(panel);
    }

    private async void OnVerifyClicked()
    {
        if (busy) return;
        string code = codeInput != null ? codeInput.text.Trim() : "";
        string error = ValidateCode(code);
        if (error != null)
        {
            SetFeedback(LanguageManager.Get(error));
            return;
        }

        busy = true;
        SetInteractable(false);
        SetFeedback(LanguageManager.Get("twoFactor.verifying"));
        try
        {
            var response = await ApiManager.Instance.VerifyTwoFactorAsync(pendingEmail, code);
            if (this == null) return;

            if (response == null)
                SetFeedback(LanguageManager.Get("msg.connectError"));
            else if (response.success && !string.IsNullOrEmpty(response.token))
                await onVerified(response);
            else
                SetFeedback(LanguageManager.ServerError(response.code, response.message, "twoFactor.error"));
        }
        catch (Exception e)
        {
            Debug.LogError($"[TwoFactorUI] Error al verificar el código: {e.GetType().Name}: {e.Message}");
            if (this != null) SetFeedback(LanguageManager.Get("msg.connectError"));
        }
        finally
        {
            busy = false;
            if (this != null) SetInteractable(true);
        }
    }

    private void SetFeedback(string message)
    {
        if (feedback != null) feedback.text = message;
    }

    private void SetInteractable(bool on)
    {
        if (verifyButton != null) verifyButton.interactable = on;
    }

    // ── Construcción (mismo patrón que PasswordRecoveryUI) ───────────────────

    private static TMP_InputField SetupCodeInput(GameObject panel)
    {
        var input = Find<TMP_InputField>(panel, "InputUsername");
        if (input == null) return null;

        input.text = "";
        input.contentType = TMP_InputField.ContentType.IntegerNumber;
        input.characterLimit = PasswordRecoveryUI.CodeLength;
        input.onValidateInput = null;
        if (input.placeholder != null) MenuUiFactory.SetKey(input.placeholder, "placeholder.code");
        if (input.TryGetComponent(out TextEntryField entry)) entry.LabelKey = "reset.codeLabel";

        var label = Find<TMP_Text>(panel, "TextLabelUsername");
        if (label != null) MenuUiFactory.SetKey(label, "reset.codeLabel");
        return input;
    }

    private static Button SetupButton(GameObject panel, string name, string key, UnityEngine.Events.UnityAction onClick)
    {
        var button = Find<Button>(panel, name);
        if (button == null) return null;
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(onClick);
        if (key != null)
            MenuUiFactory.SetKey(button.GetComponentInChildren<TMP_Text>(true), key);
        return button;
    }

    private static void SetKey(GameObject panel, string name, string key)
    {
        var text = Find<TMP_Text>(panel, name);
        if (text != null) MenuUiFactory.SetKey(text, key);
    }

    private static void Hide(GameObject panel, string name)
    {
        var child = FindChild(panel.transform, name);
        if (child != null) child.gameObject.SetActive(false);
    }

    private static T Find<T>(GameObject panel, string name) where T : Component
    {
        var child = FindChild(panel.transform, name);
        if (child == null)
        {
            Debug.LogWarning($"[TwoFactorUI] No se encuentra {name} en {panel.name}.");
            return null;
        }
        return child.GetComponent<T>();
    }

    // Hijo directo por nombre; algunos nombres de la escena llevan un espacio al final.
    private static Transform FindChild(Transform parent, string name)
    {
        foreach (Transform child in parent)
            if (child.name.Trim() == name) return child;
        return null;
    }
}
