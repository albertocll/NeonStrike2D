using System;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LoginUI : MonoBehaviour
{
    [Header("Panel Login")]
    [SerializeField] private TMP_InputField inputEmail;
    [SerializeField] private TMP_InputField inputPassword;
    [SerializeField] private Button buttonLogin;
    [SerializeField] private Button buttonGoToRegister;
    [SerializeField] private Button buttonClose;

    [Header("Panel Register")]
    [SerializeField] private TMP_InputField inputUsername;
    [SerializeField] private TMP_InputField inputEmailReg;
    [SerializeField] private TMP_InputField inputPasswordReg;
    [SerializeField] private Button buttonRegister;
    [SerializeField] private Button buttonGoToLogin;
    [SerializeField] private Button buttonCloseReg;

    [Header("Feedback")]
    [SerializeField] private TMP_Text textFeedbackLogin;
    [SerializeField] private TMP_Text textFeedbackRegister;

    [Header("Refs")]
    [SerializeField] private MenuManager menuManager;

    [Header("Recordar cuenta")]
    [SerializeField] private Toggle toggleRememberMe;

    [Header("Invitado")]
    [SerializeField] private Button buttonGuest;

    [Header("Google (issue #75)")]
    [SerializeField] private Sprite googleButtonSprite;

    private Button buttonGoogle;
    private ChooseUsernamePanel chooseUsername;
    private TwoFactorUI twoFactor;

    private static readonly Vector2 GoogleButtonPosition = new Vector2(0f, -236f);
    private static readonly Vector2 GoogleButtonSize = new Vector2(270f, 60f);

    private const string KEY_EMAIL = "remembered_email";
    private const string KEY_TOKEN = "remembered_token";
    private const string KEY_REMEMBER = "remember_me";

    // Clave de versiones anteriores que guardaba la contraseña en texto plano (issue #216).
    private const string KEY_LEGACY_PASSWORD = "remembered_password";

    // Nombre de usuario: 3-16 caracteres, letras sin tilde, números o _ (#208). Misma regla que /register.
    private const int UsernameMaxLength = 16;

    public static bool IsValidUsername(string username) =>
        System.Text.RegularExpressions.Regex.IsMatch(username, "^[A-Za-z0-9_]{3,16}$");

    private void Start()
    {
        buttonLogin.onClick.AddListener(OnLoginClicked);
        buttonGoToRegister.onClick.AddListener(() => menuManager.AbrirRegister());
        buttonClose.onClick.AddListener(() => menuManager.CerrarPaneles());
        buttonGuest.onClick.AddListener(OnGuestClicked);

        buttonRegister.onClick.AddListener(OnRegisterClicked);
        buttonGoToLogin.onClick.AddListener(() => menuManager.AbrirLogin());
        buttonCloseReg.onClick.AddListener(() => menuManager.CerrarPaneles());

        // No deja escribir ni pegar caracteres fuera de la regla del nombre de usuario.
        LimitToUsername(inputUsername);

        if (PlayerPrefs.GetInt(KEY_REMEMBER, 0) == 1)
        {
            inputEmail.text = PlayerPrefs.GetString(KEY_EMAIL, "");
            toggleRememberMe.isOn = true;
        }

        BuildPasswordRecovery();
        BuildTwoFactor();
        BuildGoogle();
    }

    public static void LimitToUsername(TMP_InputField input)
    {
        input.characterLimit = UsernameMaxLength;
        input.onValidateInput = (text, index, c) =>
            (c < 128 && (char.IsLetterOrDigit(c) || c == '_')) ? c : '\0';
    }

    // Botón oficial de Google debajo del login normal. Solo en Android y con el ID de cliente puesto;
    // en el Editor se enseña siempre para revisar el diseño.
    private void BuildGoogle()
    {
        bool configured = ApiManager.Instance != null && !string.IsNullOrWhiteSpace(ApiManager.Instance.GoogleWebClientId);
        if (googleButtonSprite == null || !(Application.isEditor || (GoogleSignIn.IsSupported && configured))) return;

        var go = new GameObject("ButtonGoogle", typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = (RectTransform)go.transform;
        rect.SetParent(inputEmail.transform.parent, false);
        rect.anchoredPosition = GoogleButtonPosition;
        rect.sizeDelta = GoogleButtonSize;
        var image = go.GetComponent<Image>();
        image.sprite = googleButtonSprite;
        image.preserveAspect = true;
        buttonGoogle = go.GetComponent<Button>();
        buttonGoogle.onClick.AddListener(OnGoogleClicked);

        // Hueco para el botón: el mensaje y el enlace de registro bajan.
        MoveDown(textFeedbackLogin.rectTransform, 74f);
        MoveDown((RectTransform)buttonGoToRegister.transform, 58f);
        foreach (Transform child in inputEmail.transform.parent)
            if (child.name.Trim() == "TextNoAccount") MoveDown((RectTransform)child, 62f);

        chooseUsername = gameObject.AddComponent<ChooseUsernamePanel>();
        chooseUsername.Build(menuManager, inputEmailReg.transform.parent.gameObject);
    }

    private static void MoveDown(RectTransform rect, float distance) =>
        rect.anchoredPosition += Vector2.down * distance;

    // Pide el id_token al sistema y lo cambia en el servidor por el mismo token que el login normal.
    // "Recordar cuenta" y cerrar sesión funcionan igual.
    private async void OnGoogleClicked()
    {
        textFeedbackLogin.text = LanguageManager.Get("msg.connecting");
        buttonGoogle.interactable = buttonLogin.interactable = false;
        try
        {
            var (idToken, errorKey) = await GoogleSignIn.GetIdTokenAsync(ApiManager.Instance.GoogleWebClientId);
            if (this == null) return;
            if (string.IsNullOrEmpty(idToken))
            {
                textFeedbackLogin.text = LanguageManager.Get(errorKey);
                return;
            }

            var response = await ApiManager.Instance.LoginWithGoogleAsync(idToken, PasswordRecoveryUI.LanguageCode());
            if (this == null) return;
            // Cuenta mixta con 2FA (issue #200): Google no basta, falta el código del correo.
            if (response != null && response.requiresTwoFactor)
            {
                textFeedbackLogin.text = "";
                twoFactor.Show(response.email);
                return;
            }
            if (response == null || !response.success)
            {
                textFeedbackLogin.text = LanguageManager.ServerError(response?.code, response?.message, "msg.connectError");
                return;
            }

            NetworkManager.Instance.SetUserData(response.userId, response.username, response.token);
            if (response.isNewAccount)
            {
                response = await chooseUsername.ShowAsync(response);
                if (this == null) return;
            }

            SaveRememberedSession(response.email, response.token);
            GameData.Username = response.username;
            await NetworkManager.Instance.ConnectAsync();
            menuManager.CerrarPaneles();
            SceneLoader.Load("CharacterSelect");
        }
        catch (Exception e)
        {
            Debug.LogError($"[LoginUI] Error en el login con Google: {e.GetType().Name}: {e.Message}");
            if (this != null) textFeedbackLogin.text = LanguageManager.Get("google.error");
        }
        finally
        {
            if (this != null) buttonGoogle.interactable = buttonLogin.interactable = true;
        }
    }

    // Enlace "¿Olvidaste tu contraseña?" y sus dos paneles (issue #199), copiados del panel de registro.
    // El enlace toma la fuente de "¿No tienes cuenta?".
    private void BuildPasswordRecovery()
    {
        var loginPanel = inputEmail.transform.parent.gameObject;
        var registerPanel = inputEmailReg.transform.parent.gameObject;
        TMP_Text linkTemplate = null;
        foreach (Transform child in loginPanel.transform)
            if (child.name.Trim() == "TextNoAccount") linkTemplate = child.GetComponent<TMP_Text>();

        var recovery = gameObject.AddComponent<PasswordRecoveryUI>();
        recovery.Build(menuManager, loginPanel, registerPanel, inputEmail, textFeedbackLogin, linkTemplate);
    }

    // Panel del código 2FA (issue #200), copia del de registro como los de recuperación.
    private void BuildTwoFactor()
    {
        twoFactor = gameObject.AddComponent<TwoFactorUI>();
        twoFactor.Build(menuManager, inputEmailReg.transform.parent.gameObject,
            response => FinishLoginAsync(response, response.email));
    }

    // Borra la contraseña que hubieran dejado guardada versiones anteriores del juego.
    public static void DeleteLegacyPassword()
    {
        if (!PlayerPrefs.HasKey(KEY_LEGACY_PASSWORD)) return;
        PlayerPrefs.DeleteKey(KEY_LEGACY_PASSWORD);
        PlayerPrefs.Save();
    }

    // Cambia el token recordado por uno nuevo (al activar/desactivar el 2FA el servidor revoca
    // el anterior, issue #200). Solo si había sesión recordada en este dispositivo.
    public static void UpdateRememberedToken(string token)
    {
        if (string.IsNullOrEmpty(token) || !PlayerPrefs.HasKey(KEY_TOKEN)) return;
        PlayerPrefs.SetString(KEY_TOKEN, token);
        PlayerPrefs.Save();
    }

    // Olvida la cuenta recordada en este dispositivo (cuenta borrada, issue #280).
    public static void ForgetRememberedAccount()
    {
        PlayerPrefs.DeleteKey(KEY_EMAIL);
        PlayerPrefs.DeleteKey(KEY_TOKEN);
        PlayerPrefs.DeleteKey(KEY_REMEMBER);
        PlayerPrefs.Save();
    }

    // Si hay una sesión recordada, valida el token contra /me y la restaura sin pedir contraseña.
    // El JWT caduca a los 30 días: pasado ese tiempo /me lo rechaza y hay que volver a iniciar sesión.
    public static async Task TryRestoreSessionAsync()
    {
        if (NetworkManager.Instance == null || ApiManager.Instance == null) return;
        if (!string.IsNullOrEmpty(NetworkManager.Instance.Token)) return;
        if (PlayerPrefs.GetInt(KEY_REMEMBER, 0) != 1) return;

        string token = PlayerPrefs.GetString(KEY_TOKEN, "");
        if (string.IsNullOrEmpty(token)) return;

        var (me, unauthorized) = await ApiManager.Instance.GetMeAsync(token);
        if (unauthorized)
        {
            // Token caducado o inválido: se borra. Si solo falló la red, se conserva para el siguiente arranque.
            PlayerPrefs.DeleteKey(KEY_TOKEN);
            PlayerPrefs.Save();
            return;
        }
        if (me == null || !int.TryParse(me.userId, out int userId)) return;

        // Durante la espera el jugador pudo entrar como invitado o iniciar sesión a mano.
        if (NetworkManager.Instance.IsGuest || !string.IsNullOrEmpty(NetworkManager.Instance.Token)) return;

        NetworkManager.Instance.SetUserData(userId, me.username, token);
        GameData.Username = me.username;

        try
        {
            await NetworkManager.Instance.ConnectAsync();
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[LoginUI] Sesión restaurada pero no se pudo conectar el WebSocket: {e.Message}");
        }
    }

    // Cierra la sesión (issue #230): borra lo recordado, olvida al usuario, cierra el WebSocket
    // y recarga el menú principal para que el login vuelva a salir vacío.
    public static async Task LogoutAsync()
    {
        PlayerPrefs.DeleteKey(KEY_TOKEN);
        PlayerPrefs.DeleteKey(KEY_EMAIL);
        PlayerPrefs.DeleteKey(KEY_REMEMBER);
        PlayerPrefs.Save();
        GameData.Username = "";

        if (NetworkManager.Instance != null)
        {
            try
            {
                await NetworkManager.Instance.LogoutAsync();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[LoginUI] Error al cerrar el WebSocket en el logout: {e.Message}");
            }
        }

        SceneManager.LoadScene("MainMenu");
    }

    public async void OnLoginClicked()
    {
        string email = inputEmail.text.Trim();
        string password = inputPassword.text.Trim();

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
        {
            textFeedbackLogin.text = LanguageManager.Get("msg.fillFields");
            return;
        }

        textFeedbackLogin.text = LanguageManager.Get("msg.connecting");
        buttonLogin.interactable = false;

        try
        {
            var response = await ApiManager.Instance.LoginAsync(email, password, PasswordRecoveryUI.LanguageCode());

            // 2FA activado (issue #200): aún no hay token, falta el código enviado al correo.
            if (response != null && response.requiresTwoFactor)
            {
                textFeedbackLogin.text = "";
                twoFactor.Show(response.email);
            }
            else if (response != null && response.success)
            {
                await FinishLoginAsync(response, email);
            }
            else
            {
                textFeedbackLogin.text = LanguageManager.ServerError(response?.code, response?.message, "msg.connectError");
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"[LoginUI] Error en login: {e}");
            string errorType = e.GetType().Name;
            string inner = e.InnerException != null ? $" | Inner: {e.InnerException.GetType().Name}: {e.InnerException.Message}" : "";
            string fullError = $"[{errorType}] {e.Message}{inner}";
            Debug.LogError(fullError);
            textFeedbackLogin.text = LanguageManager.Get("msg.connectError");
        }
        finally
        {
            if (this != null && buttonLogin != null)
                buttonLogin.interactable = true;
        }
    }

    // Cierre del login con token, igual tras la contraseña y tras el código 2FA (issue #200).
    private async Task FinishLoginAsync(LoginResponse response, string email)
    {
        SaveRememberedSession(email, response.token);
        NetworkManager.Instance.SetUserData(response.userId, response.username, response.token);
        GameData.Username = response.username;
        await NetworkManager.Instance.ConnectAsync();
        textFeedbackLogin.text = LanguageManager.Format("msg.welcome", response.username);
        await Task.Delay(1000);
        menuManager.CerrarPaneles();
        SceneLoader.Load("CharacterSelect");
    }

    // Recuerda el email y el token de sesión; la contraseña nunca se guarda.
    private void SaveRememberedSession(string email, string token)
    {
        if (toggleRememberMe.isOn)
        {
            PlayerPrefs.SetString(KEY_EMAIL, email);
            PlayerPrefs.SetString(KEY_TOKEN, token);
            PlayerPrefs.SetInt(KEY_REMEMBER, 1);
        }
        else
        {
            PlayerPrefs.DeleteKey(KEY_EMAIL);
            PlayerPrefs.DeleteKey(KEY_TOKEN);
            PlayerPrefs.SetInt(KEY_REMEMBER, 0);
        }
        PlayerPrefs.Save();
    }

    public async void OnRegisterClicked()
    {
        string username = inputUsername.text.Trim();
        string email = inputEmailReg.text.Trim();
        string password = inputPasswordReg.text.Trim();

        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
        {
            textFeedbackRegister.text = LanguageManager.Get("msg.fillFields");
            return;
        }

        if (!IsValidUsername(username))
        {
            textFeedbackRegister.text = LanguageManager.Get("msg.usernameRule");
            return;
        }

        textFeedbackRegister.text = LanguageManager.Get("msg.registering");
        buttonRegister.interactable = false;

        try
        {
            var response = await ApiManager.Instance.RegisterAsync(username, email, password);

            if (response != null && response.success)
            {
                textFeedbackRegister.text = LanguageManager.Get("msg.registered");
                menuManager.AbrirLogin();
            }
            else
            {
                textFeedbackRegister.text = LanguageManager.ServerError(response?.code, response?.message, "msg.registerError");
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"[LoginUI] Error en registro: {e}");
            string errorType = e.GetType().Name;
            string inner = e.InnerException != null ? $" | Inner: {e.InnerException.GetType().Name}: {e.InnerException.Message}" : "";
            Debug.LogError($"[{errorType}] {e.Message}{inner}");
            textFeedbackRegister.text = LanguageManager.Get("msg.connectError");
        }
        finally
        {
            buttonRegister.interactable = true;
        }
    }

    public void OnGuestClicked()
    {
        NetworkManager.Instance.SetGuestData();
        GameData.Username = "Invitado";
        SceneLoader.Load("CharacterSelect");
    }
}
