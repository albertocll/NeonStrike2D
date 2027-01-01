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
    // Lista completa de la sala en orden de entrada, cada vez que entra alguien (#78).
    public event Action<string[]> OnRoomPlayers;
    public event Action OnGameStart;
    // Nombre del jugador que se ha ido ("opponent" si el servidor es anterior a #78).
    public event Action<string> OnPlayerLeft;
    public event Action<string> OnReceiveGameState;
    public event Action<string> OnRoundEnded;
    public event Action<string> OnLoadLevel;
    public event Action<string> OnLevelStart;

    public event Action<string, string> OnInviteReceived;
    public event Action<string> OnInviteWaiting;
    public event Action<string, string> OnInviteError;
    // Nombre de quien rechaza (vacío si el servidor es anterior a #78).
    public event Action<string> OnInviteDeclined;
    // El anfitrión ha cancelado la invitación pendiente o la sala entera (#78).
    public event Action<string, string> OnInviteCancelled;
    public event Action<string, string> OnRoomCancelled;
    // El anfitrión ha iniciado la sala: toca elegir personaje.
    public event Action<string[]> OnLobbyStarted;
    public event Action OnRoomFull;
    public event Action<string> OnFriendRequestReceived;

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
                    if (pj.players != null && pj.players.Length > 0)
                        OnRoomPlayers?.Invoke(pj.players);
                    break;

                case "GameStart":
                    var gs = JsonUtility.FromJson<WsGameStart>(raw);
                    if (gs.players != null && gs.players.Length > 0)
                    {
                        // Lista completa de la sala (#78), en orden de entrada.
                        var players = new System.Collections.Generic.List<RemotePlayerInfo>();
                        foreach (var player in gs.players)
                            players.Add(new RemotePlayerInfo(player.username, player.character, players.Count));
                        GameData.SetCoopPlayers(players, Username);
                    }
                    else
                    {
                        // Servidor anterior a #78: solo vienen los dos jugadores.
                        string remoteUser = gs.user1 == Username ? gs.user2 : gs.user1;
                        string remoteChar = gs.user1 == Username ? gs.char2 : gs.char1;
                        GameData.RemoteUsername = remoteUser;
                        GameData.RemoteCharacter = remoteChar;
                    }
                    OnGameStart?.Invoke();
                    break;

                case "PlayerLeft":
                    var pl = JsonUtility.FromJson<WsPlayerLeft>(raw);
                    OnPlayerLeft?.Invoke(string.IsNullOrEmpty(pl.username) ? "opponent" : pl.username);
                    break;

                case "LobbyStarted":
                    var lb = JsonUtility.FromJson<WsLobbyStarted>(raw);
                    OnLobbyStarted?.Invoke(lb.players ?? Array.Empty<string>());
                    break;

                case "InviteCancelled":
                    var ic = JsonUtility.FromJson<WsInviteCancelled>(raw);
                    OnInviteCancelled?.Invoke(ic.fromUsername, ic.roomId);
                    break;

                case "RoomCancelled":
                    var rc = JsonUtility.FromJson<WsInviteCancelled>(raw);
                    OnRoomCancelled?.Invoke(rc.fromUsername, rc.roomId);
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
                    var id = JsonUtility.FromJson<WsInviteDeclined>(raw);
                    OnInviteDeclined?.Invoke(id.username ?? "");
                    break;

                case "FriendRequestReceived":
                    var fr = JsonUtility.FromJson<WsFriendRequest>(raw);
                    OnFriendRequestReceived?.Invoke(fr.fromUsername);
                    break;

                case "RoomFull":
                    Debug.LogWarning("[NetworkManager] La sala está llena");
                    OnRoomFull?.Invoke();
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

    // Sin roomId crea sala nueva; con roomId invita a uno más a la sala del anfitrión (#78).
    public async Task SendInviteAsync(string toUsername, string roomId = null)
    {
        if (string.IsNullOrEmpty(roomId))
            SendMessage("SendInvite", Username, toUsername);
        else
            SendMessage("SendInvite", Username, toUsername, roomId);
        await Task.CompletedTask;
    }

    // Anfitrión: iniciar la sala con los que hayan aceptado (mínimo 2 en total).
    public async Task StartLobbyAsync(string roomId)
    {
        SendMessage("StartLobby", roomId);
        await Task.CompletedTask;
    }

    // Salir de la sala antes de empezar; si es el anfitrión, el servidor la cancela entera.
    public async Task LeaveRoomAsync(string roomId)
    {
        SendMessage("LeaveRoom", roomId);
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
    }

    private void OnDestroy()
    {
        _ = DisconnectAsync();
    }
}

// ── DTOs WebSocket ───────────────────────────────────────────────────────────

[Serializable] public class WsMessage { public string type; }
[Serializable] public class WsOutgoing { public string type; public string[] args; }
[Serializable] public class WsPlayerJoined { public string type; public string username; public int count; public string character; public string[] players; public int maxPlayers; }
[Serializable] public class WsPlayerInfo { public string username; public string character; }
[Serializable] public class WsGameStart { public string type; public string user1; public string char1; public string user2; public string char2; public WsPlayerInfo[] players; public int count; }
[Serializable] public class WsPlayerLeft { public string type; public string username; }
[Serializable] public class WsLobbyStarted { public string type; public string roomId; public string[] players; }
[Serializable] public class WsInviteCancelled { public string type; public string roomId; public string fromUsername; }
[Serializable] public class WsInviteDeclined { public string type; public string username; }
[Serializable] public class WsGameState { public string type; public string stateJson; }
[Serializable] public class WsRoundEnded { public string type; public string winner; }
[Serializable] public class WsLevel { public string type; public string scene; }
[Serializable] public class WsInviteReceived { public string type; public string fromUsername; public string roomId; }
[Serializable] public class WsInviteWaiting { public string type; public string roomId; }
[Serializable] public class WsInviteError { public string type; public string message; public string code; }
[Serializable] public class WsFriendRequest { public string type; public string fromUsername; }