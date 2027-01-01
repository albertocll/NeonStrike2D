using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NativeWebSocket;
using UnityEngine;

public class NetworkManager : MonoBehaviour
{
    public static NetworkManager Instance { get; private set; }

    [Header("Config")]
    [SerializeField] private string serverUrl = "https://neonstrike2d-production.up.railway.app";

    private WebSocket _ws;

    public int UserId { get; private set; }
    public string Username { get; private set; }
    public string Token { get; private set; }
    public bool IsGuest { get; private set; }
    public bool IsConnected => _ws != null && _ws.State == WebSocketState.Open;

    public event Action<string, int, string> OnPlayerJoined;
    public event Action OnGameStart;
    public event Action<string> OnPlayerLeft;
    public event Action<string> OnReceiveGameState;
    public event Action<string> OnRoundEnded;
    public event Action<string> OnLoadLevel;
    public event Action<string> OnLevelStart;

    public event Action<string, string> OnInviteReceived;
    public event Action<string> OnInviteWaiting;
    public event Action<string, string> OnInviteError;
    public event Action OnInviteDeclined;
    public event Action<string> OnFriendRequestReceived;
    public event Action<string, string, string> OnChatMessageReceived;
    public event Action<string, string, string> OnChatMessageSent;
    public event Action<string, string> OnChatError;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        _ = UnityMainThreadDispatcher.Instance;
    }

    public void SetUserData(int userId, string username, string token)
    {
        UserId = userId;
        Username = username;
        Token = token;
        IsGuest = false;
    }

    public void SetGuestData()
    {
        UserId = -1;
        Username = "Invitado_" + UnityEngine.Random.Range(1000, 9999);
        Token = null;
        IsGuest = true;
    }

    // Cierre de sesión (issue #230): olvida al usuario y cierra el WebSocket para que los amigos lo vean desconectado.
    public async Task LogoutAsync()
    {
        UserId = 0;
        Username = null;
        Token = null;
        IsGuest = false;
        ChatSessionStore.ClearAll();
        await DisconnectAsync();
    }

    private TaskCompletionSource<bool> _connectTcs;

    public async Task ConnectAsync(string roomId = null)
    {
        _connectTcs = new TaskCompletionSource<bool>();

        // Con sesión, el servidor saca el nombre del jugador del token (no de los mensajes).
        var headers = new Dictionary<string, string>();
        if (!string.IsNullOrEmpty(Token))
            headers["Authorization"] = $"Bearer {Token}";
        _ws = new WebSocket(serverUrl, headers);

        _ws.OnOpen += () =>
        {
            Debug.Log("[NetworkManager] WebSocket conectado");
            SendMessage("Register", Username);
            if (roomId != null)
                SendMessage("JoinRoom", roomId, Username, GameData.SelectedCharacter);
            _connectTcs.TrySetResult(true);
        };

        _ws.OnMessage += (bytes) =>
        {
            string message = System.Text.Encoding.UTF8.GetString(bytes);
            UnityMainThreadDispatcher.Instance.Enqueue(() => HandleMessage(message));
        };

        _ws.OnError += (error) =>
        {
            Debug.LogError($"[NetworkManager] WebSocket error: {error}");
            _connectTcs.TrySetException(new Exception(error));
        };

        _ws.OnClose += (code) =>
        {
            Debug.Log($"[NetworkManager] WebSocket cerrado: {code}");
        };

        _ws.Connect();
        await _connectTcs.Task;
    }

    private void Update()
    {
        if (_ws != null)
            _ws.DispatchMessageQueue();
    }

    private void HandleMessage(string raw)
    {
        try
        {
            var msg = JsonUtility.FromJson<WsMessage>(raw);

            switch (msg.type)
            {
                case "Registered":
                    Debug.Log("[NetworkManager] Registrado en servidor");
                    break;

                case "PlayerJoined":
                    var pj = JsonUtility.FromJson<WsPlayerJoined>(raw);
                    OnPlayerJoined?.Invoke(pj.username, pj.count, pj.character);
                    break;

                case "GameStart":
                    var gs = JsonUtility.FromJson<WsGameStart>(raw);
                    string remoteUser = gs.user1 == Username ? gs.user2 : gs.user1;
                    string remoteChar = gs.user1 == Username ? gs.char2 : gs.char1;
                    GameData.RemoteUsername = remoteUser;
                    GameData.RemoteCharacter = remoteChar;
                    OnGameStart?.Invoke();
                    break;

                case "PlayerLeft":
                    OnPlayerLeft?.Invoke("opponent");
                    break;

                case "ReceiveGameState":
                    var state = JsonUtility.FromJson<WsGameState>(raw);
                    OnReceiveGameState?.Invoke(state.stateJson);
                    break;

                case "RoundEnded":
                    var re = JsonUtility.FromJson<WsRoundEnded>(raw);
                    OnRoundEnded?.Invoke(re.winner);
                    break;

                case "LoadLevel":
                    var ll = JsonUtility.FromJson<WsLevel>(raw);
                    OnLoadLevel?.Invoke(ll.scene);
                    break;

                case "LevelStart":
                    var ls = JsonUtility.FromJson<WsLevel>(raw);
                    OnLevelStart?.Invoke(ls.scene);
                    break;

                case "InviteReceived":
                    var ir = JsonUtility.FromJson<WsInviteReceived>(raw);
                    OnInviteReceived?.Invoke(ir.fromUsername, ir.roomId);
                    break;

                case "InviteWaiting":
                    var iw = JsonUtility.FromJson<WsInviteWaiting>(raw);
                    GameData.RoomId = iw.roomId;
                    SendMessage("JoinRoom", iw.roomId, Username, GameData.SelectedCharacter);
                    OnInviteWaiting?.Invoke(iw.roomId);
                    break;

                case "InviteError":
                    var ie = JsonUtility.FromJson<WsInviteError>(raw);
                    OnInviteError?.Invoke(ie.code, ie.message);
                    break;

                case "InviteDeclined":
                    OnInviteDeclined?.Invoke();
                    break;

                case "ChatMessageReceived":
                    var cm = JsonUtility.FromJson<WsChatMessage>(raw);
                    // Se guarda en memoria de la sesión aunque el panel esté cerrado (sin leer).
                    ChatSessionStore.AddIncoming(cm.fromUsername, cm.message, false);
                    OnChatMessageReceived?.Invoke(cm.fromUsername, cm.message, cm.timestamp);
                    break;

                case "ChatMessageSent":
                    var cs = JsonUtility.FromJson<WsChatSent>(raw);
                    ChatSessionStore.AddOwn(cs.toUsername, cs.message);
                    OnChatMessageSent?.Invoke(cs.toUsername, cs.message, cs.timestamp);
                    break;

                case "ChatError":
                    var ce = JsonUtility.FromJson<WsChatError>(raw);
                    OnChatError?.Invoke(ce.code, ce.message);
                    break;

                case "FriendRequestReceived":
                    var fr = JsonUtility.FromJson<WsFriendRequest>(raw);
                    OnFriendRequestReceived?.Invoke(fr.fromUsername);
                    break;

                case "RoomFull":
                    Debug.LogWarning("[NetworkManager] La sala está llena");
                    break;

                case "JoinRejected":
                    Debug.LogWarning("[NetworkManager] El servidor no deja entrar en la sala");
                    break;

                case "RegisterRejected":
                    Debug.LogWarning("[NetworkManager] El servidor no acepta el registro de este nombre");
                    break;

                default:
                    Debug.LogWarning($"[NetworkManager] Mensaje desconocido: {msg.type}");
                    break;
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"[NetworkManager] Error procesando mensaje: {e.Message}\nRaw: {raw}");
        }
    }

    private async void SendMessage(string type, params string[] args)
    {
        if (!IsConnected) return;
        var msg = new WsOutgoing { type = type, args = args };
        string json = JsonUtility.ToJson(msg);
        await _ws.SendText(json);
    }

    public async Task SendInviteAsync(string toUsername)
    {
        SendMessage("SendInvite", Username, toUsername);
        await Task.CompletedTask;
    }

    public async Task SendFriendRequestSignalRAsync(string toUsername)
    {
        SendMessage("SendFriendRequest", Username, toUsername);
        await Task.CompletedTask;
    }

    public async Task AcceptInviteAsync(string roomId)
    {
        SendMessage("AcceptInvite", Username, roomId, GameData.SelectedCharacter);
        await Task.CompletedTask;
    }

    public async Task DeclineInviteAsync(string fromUsername)
    {
        SendMessage("DeclineInvite", fromUsername);
        await Task.CompletedTask;
    }

    public async Task SendGameStateAsync(string roomId, string stateJson)
    {
        SendMessage("SendGameState", roomId, stateJson);
        await Task.CompletedTask;
    }

    public async Task SendPlayerReadyAsync(string roomId, string character)
    {
        SendMessage("PlayerReady", roomId, Username, character);
        await Task.CompletedTask;
    }

    // Anfitrion: ha muerto su jefe; el servidor manda LoadLevel a los dos.
    public async Task SendLevelCompleteAsync(string roomId, string sceneName)
    {
        SendMessage("LevelComplete", roomId, sceneName);
        await Task.CompletedTask;
    }

    // Cada cliente al terminar de cargar el nivel; con los dos avisos el servidor manda LevelStart.
    public async Task SendLevelLoadedAsync(string roomId, string sceneName)
    {
        SendMessage("LevelLoaded", roomId, sceneName);
        await Task.CompletedTask;
    }

    // Chat 1 a 1 con un amigo online (issue #67). El servidor comprueba amistad y bloqueo;
    // el mensaje propio se pinta al llegar la confirmación ChatMessageSent.
    public async Task SendChatMessageAsync(string toUsername, string message)
    {
        string clean = ChatClientRules.Clean(message);
        if (clean == null || string.IsNullOrEmpty(toUsername)) return;
        SendMessage("SendChatMessage", toUsername, clean);
        await Task.CompletedTask;
    }

    public async Task DisconnectAsync()
    {
        if (_ws != null && _ws.State == WebSocketState.Open)
            await _ws.Close();
    }

    // Tras cambiar el nombre de usuario (issue #75): el servidor registra el WebSocket por nombre,
    // así que si estaba abierto se cierra y se abre de nuevo con el nombre y el token nuevos.
    public async Task ApplyUsernameChangeAsync(string username, string token)
    {
        bool wasConnected = IsConnected;
        SetUserData(UserId, username, token);
        if (!wasConnected) return;

        await DisconnectAsync();
        await ConnectAsync();
    }

    // Olvida al usuario tras borrar su cuenta (issue #280).
    public void ClearUserData()
    {
        UserId = 0;
        Username = null;
        Token = null;
        IsGuest = false;
        ChatSessionStore.ClearAll();
    }

    private void OnDestroy()
    {
        _ = DisconnectAsync();
    }
}

// ── DTOs WebSocket ───────────────────────────────────────────────────────────

[Serializable] public class WsMessage { public string type; }
[Serializable] public class WsOutgoing { public string type; public string[] args; }
[Serializable] public class WsPlayerJoined { public string type; public string username; public int count; public string character; }
[Serializable] public class WsGameStart { public string type; public string user1; public string char1; public string user2; public string char2; }
[Serializable] public class WsGameState { public string type; public string stateJson; }
[Serializable] public class WsRoundEnded { public string type; public string winner; }
[Serializable] public class WsLevel { public string type; public string scene; }
[Serializable] public class WsInviteReceived { public string type; public string fromUsername; public string roomId; }
[Serializable] public class WsInviteWaiting { public string type; public string roomId; }
[Serializable] public class WsInviteError { public string type; public string message; public string code; }
[Serializable] public class WsFriendRequest { public string type; public string fromUsername; }
[Serializable] public class WsChatMessage { public string type; public string fromUsername; public string message; public string timestamp; }
[Serializable] public class WsChatSent { public string type; public string toUsername; public string message; public string timestamp; }
[Serializable] public class WsChatError { public string type; public string message; public string code; }