using System;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Panel para elegir nombre la primera vez que se entra con Google (issue #75). Es una copia del panel
// de registro con un solo campo, que sale con el nombre propuesto por el servidor ya escrito.
public class ChooseUsernamePanel : MonoBehaviour
{
    // El campo baja para quedar centrado entre el título y el botón.
    private const float FieldOffset = 116f;

    private MenuManager menu;
    private GameObject panel;
    private TMP_InputField input;
    private TMP_Text feedback;
    private Button confirm;

    private TaskCompletionSource<LoginResponse> pending;
    private LoginResponse current;

    public void Build(MenuManager menuManager, GameObject registerPanel)
    {
        menu = menuManager;
        panel = Instantiate(registerPanel, registerPanel.transform.parent);
        panel.name = "PanelChooseUsername";
        panel.SetActive(false);
        panel.transform.SetSiblingIndex(registerPanel.transform.GetSiblingIndex() + 1);
        menu.AddPanel(panel);

        foreach (Transform child in panel.transform)
        {
            switch (child.name.Trim())
            {
                case "TextTitle": MenuUiFactory.SetKey(child.GetComponent<TMP_Text>(), "username.title"); break;
                case "InputUsername":
                    input = child.GetComponent<TMP_InputField>();
                    ((RectTransform)child).anchoredPosition += Vector2.down * FieldOffset;
                    break;
                case "TextLabelUsername": ((RectTransform)child).anchoredPosition += Vector2.down * FieldOffset; break;
                case "TextFeedbackRegister": feedback = child.GetComponent<TMP_Text>(); break;
                case "ButtonRegister": confirm = child.GetComponent<Button>(); break;
                // Sin cerrar ni volver: hay que confirmar un nombre, aunque sea el propuesto.
                default: child.gameObject.SetActive(false); break;
            }
        }

        LoginUI.LimitToUsername(input);
        confirm.onClick = new Button.ButtonClickedEvent();
        confirm.onClick.AddListener(OnConfirm);
        MenuUiFactory.SetKey(confirm.GetComponentInChildren<TMP_Text>(true), "username.confirm");
    }

    // Termina cuando el nombre queda guardado. Devuelve la respuesta con el token vigente: el nuevo si
    // se cambió el nombre o el de entrada si se dejó el propuesto.
    public Task<LoginResponse> ShowAsync(LoginResponse login)
    {
        current = login;
        pending = new TaskCompletionSource<LoginResponse>();
        input.text = login.username;
        feedback.text = "";
        confirm.interactable = true;
        menu.AbrirPanel(panel);
        return pending.Task;
    }

    private async void OnConfirm()
    {
        string username = input.text.Trim();
        if (username == current.username)
        {
            pending.TrySetResult(current);
            return;
        }
        if (!LoginUI.IsValidUsername(username))
        {
            feedback.text = LanguageManager.Get("msg.usernameRule");
            return;
        }

        confirm.interactable = false;
        feedback.text = LanguageManager.Get("username.saving");
        try
        {
            var response = await ApiManager.Instance.ChangeUsernameAsync(username);
            if (this == null) return;

            if (response != null && response.success)
            {
                await NetworkManager.Instance.ApplyUsernameChangeAsync(response.username, response.token);
                pending.TrySetResult(response);
                return;
            }
            feedback.text = LanguageManager.ServerError(response?.code, response?.message, "msg.connectError");
        }
        catch (Exception e)
        {
            Debug.LogError($"[ChooseUsernamePanel] Error al cambiar el nombre: {e.GetType().Name}: {e.Message}");
            if (this == null) return;
            feedback.text = LanguageManager.Get("msg.connectError");
        }
        confirm.interactable = true;
    }
}
