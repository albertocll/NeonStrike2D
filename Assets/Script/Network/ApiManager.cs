using System;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

public class ApiManager : MonoBehaviour
{
    public static ApiManager Instance { get; private set; }

    [SerializeField] private string serverUrl = "https://neonstrike2d-production.up.railway.app";

    // ID de cliente OAuth de tipo "Aplicación web" de Google Cloud (issue #75). El mismo valor que
    // Google__ClientId en el servidor. No es secreto. Vacío, el botón de Google no se muestra.
    [SerializeField] private string googleWebClientId = "";

    public string GoogleWebClientId => googleWebClientId;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    // LOGIN. Si la cuenta tiene 2FA (issue #200), la respuesta trae requiresTwoFactor y no trae
    // token: hay que verificar el código del correo con VerifyTwoFactorAsync.
    public async Task<LoginResponse> LoginAsync(string email, string password, string language = null)
    {
        var body = JsonUtility.ToJson(new LoginRequest { email = email, password = password, language = language });
        var result = await PostAsync("/login", body);
        return string.IsNullOrEmpty(result) ? null : JsonUtility.FromJson<LoginResponse>(result);
    }

    // VERIFICACIÓN 2FA (issue #200): correo + código de 6 dígitos -> token, como un login normal.
    public async Task<LoginResponse> VerifyTwoFactorAsync(string email, string code)
    {
        var body = JsonUtility.ToJson(new VerifyTwoFactorRequest { email = email, code = code });
        var result = await PostAsync("/auth/login/verify-2fa", body);
        return string.IsNullOrEmpty(result) ? null : JsonUtility.FromJson<LoginResponse>(result);
    }

    // ACTIVAR/DESACTIVAR 2FA (issue #200) desde ajustes, confirmando la contraseña. La respuesta
    // trae un token nuevo: el anterior deja de valer en cuanto cambia el ajuste.
    public async Task<TwoFactorResponse> SetTwoFactorAsync(bool enabled, string password)
    {
        if (NetworkManager.Instance == null || string.IsNullOrEmpty(NetworkManager.Instance.Token)) return null;
        var body = JsonUtility.ToJson(new SetTwoFactorRequest { enabled = enabled, password = password });
        var result = await SendAsync("PUT", "/me/two-factor", body, NetworkManager.Instance.Token);
        return string.IsNullOrEmpty(result) ? null : JsonUtility.FromJson<TwoFactorResponse>(result);
    }

    // LOGIN CON GOOGLE (issue #75): el servidor verifica el id_token y devuelve el mismo token que /login.
    // Si la cuenta mixta tiene 2FA (issue #200), devuelve requiresTwoFactor sin token, como el login normal.
    public async Task<LoginResponse> LoginWithGoogleAsync(string idToken, string language = null)
    {
        var body = JsonUtility.ToJson(new GoogleLoginRequest { idToken = idToken, language = language });
        var result = await PostAsync("/auth/google", body);
        return string.IsNullOrEmpty(result) ? null : JsonUtility.FromJson<LoginResponse>(result);
    }

    // CAMBIO DE NOMBRE (issue #75): devuelve un token nuevo con el nombre cambiado.
    public async Task<LoginResponse> ChangeUsernameAsync(string username)
    {
        var body = JsonUtility.ToJson(new ChangeUsernameRequest { username = username });
        var result = await SendAsync("PUT", "/me/username", body, NetworkManager.Instance.Token);
        return string.IsNullOrEmpty(result) ? null : JsonUtility.FromJson<LoginResponse>(result);
    }

    // REGISTRO
    public async Task<RegisterResponse> RegisterAsync(string username, string email, string password)
    {
        var body = JsonUtility.ToJson(new RegisterRequest
        {
            username = username,
            email = email,
            password = password
        });
        var result = await PostAsync("/register", body);
        return JsonUtility.FromJson<RegisterResponse>(result);
    }

    // RECUPERAR CONTRASEÑA (issue #199). null si no hay conexión con el servidor.
    public async Task<RegisterResponse> ForgotPasswordAsync(string email, string language)
    {
        var body = JsonUtility.ToJson(new ForgotPasswordRequest { email = email, language = language });
        var result = await PostAsync("/password/forgot", body);
        return string.IsNullOrEmpty(result) ? null : JsonUtility.FromJson<RegisterResponse>(result);
    }

    public async Task<RegisterResponse> ResetPasswordAsync(string email, string code, string newPassword)
    {
        var body = JsonUtility.ToJson(new ResetPasswordRequest { email = email, code = code, newPassword = newPassword });
        var result = await PostAsync("/password/reset", body);
        return string.IsNullOrEmpty(result) ? null : JsonUtility.FromJson<RegisterResponse>(result);
    }

    // SESIÓN: valida un token guardado. unauthorized = true solo si el servidor responde 401;
    // si falla la red, me es null y unauthorized es false (el token sigue siendo utilizable más tarde).
    public async Task<(MeResponse me, bool unauthorized)> GetMeAsync(string token)
    {
        using var request = UnityWebRequest.Get($"{serverUrl}/me");
        request.SetRequestHeader("Authorization", $"Bearer {token}");

        var operation = request.SendWebRequest();
        while (!operation.isDone)
            await Task.Yield();

        if (request.responseCode == 401) return (null, true);
        if (request.result != UnityWebRequest.Result.Success) return (null, false);
        return (JsonUtility.FromJson<MeResponse>(request.downloadHandler.text), false);
    }

    // RANKING
    public async Task<string> GetRankingAsync()
    {
        return await GetAsync("/ranking");
    }

    // GUARDAR RESULTADO: devuelve los diamantes ganados y el saldo (issue #201), o null si no llega respuesta.
    public async Task<MatchResultResponse> SaveMatchResultAsync(int userId, int bestWave, int score = 0)
    {
        var body = JsonUtility.ToJson(new MatchResultRequest
        {
            userId = userId,
            bestWave = bestWave,
            score = score
        });
        var result = await PostAsync("/match/result", body, NetworkManager.Instance.Token);
        return string.IsNullOrEmpty(result) ? null : JsonUtility.FromJson<MatchResultResponse>(result);
    }

    // SALDO DE DIAMANTES (issue #201): null si no hay sesión o falla la red.
    public async Task<int?> GetDiamondsAsync()
    {
        if (NetworkManager.Instance == null || string.IsNullOrEmpty(NetworkManager.Instance.Token)) return null;
        var result = await GetAsync("/me/diamonds", NetworkManager.Instance.Token);
        if (string.IsNullOrEmpty(result)) return null;
        return JsonUtility.FromJson<DiamondsResponse>(result).diamonds;
    }

    // TIENDA DE SKINS (issue #115): catálogo con lo que ya tiene el jugador y su saldo. null si no
    // hay sesión o falla la red.
    public async Task<ShopSkinsResponse> GetShopSkinsAsync()
    {
        if (NetworkManager.Instance == null || string.IsNullOrEmpty(NetworkManager.Instance.Token)) return null;
        var result = await GetAsync("/shop/skins", NetworkManager.Instance.Token);
        return string.IsNullOrEmpty(result) ? null : JsonUtility.FromJson<ShopSkinsResponse>(result);
    }

    // DESBLOQUEAR SKIN (issue #115): el cliente solo manda el id, el precio lo pone el servidor.
    // null si falla la red; si no hay saldo o ya la tiene, devuelve success=false con el código.
    public async Task<UnlockSkinResponse> UnlockSkinAsync(string skinId)
    {
        if (NetworkManager.Instance == null || string.IsNullOrEmpty(NetworkManager.Instance.Token)) return null;
        var body = JsonUtility.ToJson(new UnlockSkinRequest { skinId = skinId });
        var result = await PostAsync("/shop/skins/unlock", body, NetworkManager.Instance.Token);
        return string.IsNullOrEmpty(result) ? null : JsonUtility.FromJson<UnlockSkinResponse>(result);
    }

    // AMIGOS
    public async Task<string> SendFriendRequestAsync(string username)
    {
        return await PostAsync($"/friends/request/{username}", "{}", NetworkManager.Instance.Token);
    }

    public async Task<string> AcceptFriendRequestAsync(int requesterId)
    {
        return await PostAsync($"/friends/accept/{requesterId}", "{}", NetworkManager.Instance.Token);
    }

    public async Task<string> GetOnlineFriendsAsync()
    {
        return await GetAsync("/friends/online", NetworkManager.Instance.Token);
    }

    // HTTP POST
    private Task<string> PostAsync(string endpoint, string json, string token = null) =>
        SendAsync("POST", endpoint, json, token);

    private async Task<string> SendAsync(string method, string endpoint, string json, string token)
    {
        var request = new UnityWebRequest($"{serverUrl}{endpoint}", method);
        byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
        request.uploadHandler = new UploadHandlerRaw(bodyRaw);
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        if (token != null)
            request.SetRequestHeader("Authorization", $"Bearer {token}");

        var operation = request.SendWebRequest();
        while (!operation.isDone)
            await Task.Yield();

        if (request.result == UnityWebRequest.Result.ConnectionError)
        {
            return null;
        }

        return request.downloadHandler.text;
    }

    // HTTP GET
    private async Task<string> GetAsync(string endpoint, string token = null)
    {
        var request = UnityWebRequest.Get($"{serverUrl}{endpoint}");
        if (token != null)
            request.SetRequestHeader("Authorization", $"Bearer {token}");

        var operation = request.SendWebRequest();
        while (!operation.isDone)
            await Task.Yield();

        if (request.result != UnityWebRequest.Result.Success)
        {
            return null;
        }

        return request.downloadHandler.text;
    }

    // USUARIOS
    public async Task<int?> GetUserIdByUsernameAsync(string username)
    {
        var result = await GetAsync($"/users/{username}", NetworkManager.Instance.Token);
        if (string.IsNullOrEmpty(result)) return null;
        var response = JsonUtility.FromJson<UserResponse>(result);
        return response?.userId;
    }

    // BORRADO DE CUENTA (issue #280): true si el servidor ha borrado la cuenta y sus datos.
    public async Task<bool> DeleteAccountAsync()
    {
        using var request = UnityWebRequest.Delete($"{serverUrl}/me");
        request.SetRequestHeader("Authorization", $"Bearer {NetworkManager.Instance.Token}");

        var operation = request.SendWebRequest();
        while (!operation.isDone)
            await Task.Yield();

        return request.result == UnityWebRequest.Result.Success;
    }
}

// DTOs
[Serializable] public class LoginRequest { public string email; public string password; public string language; }
[Serializable] public class LoginResponse { public bool success; public string message; public string code; public int userId; public string username; public string email; public string token; public bool isNewAccount; public bool requiresTwoFactor; public bool twoFactorEnabled; }
[Serializable] public class GoogleLoginRequest { public string idToken; public string language; }
[Serializable] public class ChangeUsernameRequest { public string username; }
// /me devuelve userId como texto porque sale directamente del claim del JWT.
[Serializable] public class MeResponse { public string userId; public string username; public string email; public bool twoFactorEnabled; }
[Serializable] public class RegisterRequest { public string username; public string email; public string password; }
[Serializable] public class RegisterResponse { public bool success; public string message; public string code; }
[Serializable] public class ForgotPasswordRequest { public string email; public string language; }
[Serializable] public class VerifyTwoFactorRequest { public string email; public string code; }
[Serializable] public class SetTwoFactorRequest { public bool enabled; public string password; }
// token: al cambiar el 2FA el servidor revoca las sesiones anteriores y devuelve uno nuevo para este cliente.
[Serializable] public class TwoFactorResponse { public bool success; public string message; public string code; public bool twoFactorEnabled; public string token; }
[Serializable] public class ResetPasswordRequest { public string email; public string code; public string newPassword; }
[Serializable] public class RankingEntry { public int userId; public string username; public int bestWave; public int score; }
[Serializable] public class RankingList { public RankingEntry[] items; }
[Serializable] public class MatchResultResponse { public bool success; public int diamondsEarned; public int diamonds; }
[Serializable] public class DiamondsResponse { public int diamonds; }
[Serializable] public class MatchResultRequest { public int userId; public int bestWave; public int score; }
[Serializable] public class FriendRequestResponse { public bool success; public string message; public string code; }
[Serializable] public class OnlineFriendsResponse { public string[] items; }
[Serializable] public class UserResponse { public int userId; public string username; }
// Tienda de skins (issue #115). El servidor manda los campos en minúscula (id, character, price, owned).
[Serializable] public class ShopSkinsResponse { public int diamonds; public ShopSkinDto[] skins; }
[Serializable] public class ShopSkinDto { public string id; public string character; public int price; public bool owned; }
[Serializable] public class UnlockSkinRequest { public string skinId; }
[Serializable] public class UnlockSkinResponse { public bool success; public string message; public string code; public string skinId; public int diamonds; }