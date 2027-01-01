using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class MultiplayerUI : MonoBehaviour
{
    [Header("Panel Invitar")]
    [SerializeField] private GameObject invitePanel;
    [SerializeField] private TMP_InputField inputFriendUsername;
    [SerializeField] private Button buttonSendInvite;
    [SerializeField] private Button buttonAddFriend;
    [SerializeField] private TMP_Text textInviteStatus;

    [Header("Panel Recibir Invitación")]
    [SerializeField] private GameObject receivePanel;
    [SerializeField] private TMP_Text textInviteFrom;
    [SerializeField] private Button buttonAccept;
    [SerializeField] private Button buttonDecline;

    [Header("Panel Solicitud de Amistad")]
    [SerializeField] private GameObject friendRequestPanel;
    [SerializeField] private TMP_Text textFriendRequestFrom;
    [SerializeField] private Button buttonAcceptFriend;
    [SerializeField] private Button buttonDeclineFriend;

    [Header("Lista Amigos Online")]
    [SerializeField] private Transform friendListContent;
    [SerializeField] private GameObject friendRowPrefab;
    [SerializeField] private TMP_Text textNoFriends;

    private string _pendingRoomId;
    private string _pendingFromUsername;
    private string _pendingFriendRequestFrom;
    private System.Threading.CancellationTokenSource _refreshCts;

    // Sala cooperativa de 3-4 jugadores (#78): invitados pendientes y ya dentro.
    private readonly HashSet<string> _pendingInvites = new HashSet<string>();
    private readonly List<string> _roomPlayers = new List<string>();
    private string _lastInviteTarget;
    private bool _lobbyStarted;

    // Panel de sala creado en tiempo de ejecución, sin tocar la escena.
    private GameObject _lobbyPanel;
    private TMP_Text _lobbyTitle;
    private TMP_Text _lobbyList;
    private Button _buttonStartGame;
    private TMP_Text _textStartGame;
    private Button _buttonCancelLobby;
    private TMP_Text _textCancelLobby;

    private void Start()
    {
        buttonSendInvite.onClick.AddListener(OnSendInviteClicked);
        buttonAddFriend.onClick.AddListener(OnAddFriendClicked);
        buttonAccept.onClick.AddListener(OnAcceptClicked);
        buttonDecline.onClick.AddListener(OnDeclineClicked);
        buttonAcceptFriend.onClick.AddListener(OnAcceptFriendClicked);
        buttonDeclineFriend.onClick.AddListener(OnDeclineFriendClicked);
        BuildLobbyPanel();
        RefreshLobby();
    }

    private void OnEnable()
    {
        if (NetworkManager.Instance == null) return;

        NetworkManager.Instance.OnInviteReceived += OnInviteReceived;
        NetworkManager.Instance.OnInviteWaiting += OnInviteWaiting;
        NetworkManager.Instance.OnInviteError += OnInviteError;
        NetworkManager.Instance.OnInviteDeclined += OnInviteDeclined;
        NetworkManager.Instance.OnInviteCancelled += OnInviteCancelled;
        NetworkManager.Instance.OnRoomCancelled += OnRoomCancelled;
        NetworkManager.Instance.OnLobbyStarted += OnLobbyStarted;
        NetworkManager.Instance.OnPlayerJoined += OnPlayerJoined;
        NetworkManager.Instance.OnRoomPlayers += OnRoomPlayers;
        NetworkManager.Instance.OnPlayerLeft += OnPlayerLeft;
        NetworkManager.Instance.OnRoomFull += OnRoomFull;
        NetworkManager.Instance.OnGameStart += OnGameStart;
        NetworkManager.Instance.OnFriendRequestReceived += OnFriendRequestReceived;

        _ = LoadOnlineFriendsAsync();
        _refreshCts = new System.Threading.CancellationTokenSource();
        _ = RefreshFriendsLoopAsync(_refreshCts.Token);
    }

    private void OnDisable()
    {
        if (NetworkManager.Instance == null) return;
        NetworkManager.Instance.OnInviteReceived -= OnInviteReceived;
        NetworkManager.Instance.OnInviteWaiting -= OnInviteWaiting;
        NetworkManager.Instance.OnInviteError -= OnInviteError;
        NetworkManager.Instance.OnInviteDeclined -= OnInviteDeclined;
        NetworkManager.Instance.OnInviteCancelled -= OnInviteCancelled;
        NetworkManager.Instance.OnRoomCancelled -= OnRoomCancelled;
        NetworkManager.Instance.OnLobbyStarted -= OnLobbyStarted;
        NetworkManager.Instance.OnPlayerJoined -= OnPlayerJoined;
        NetworkManager.Instance.OnRoomPlayers -= OnRoomPlayers;
        NetworkManager.Instance.OnPlayerLeft -= OnPlayerLeft;
        NetworkManager.Instance.OnRoomFull -= OnRoomFull;
        NetworkManager.Instance.OnGameStart -= OnGameStart;
        NetworkManager.Instance.OnFriendRequestReceived -= OnFriendRequestReceived;

        _refreshCts?.Cancel();
    }

    private async void ShowStatus(string message, int durationMs = 3000)
    {
        textInviteStatus.text = message;
        await System.Threading.Tasks.Task.Delay(durationMs);
        textInviteStatus.text = "";
    }

    private async System.Threading.Tasks.Task LoadOnlineFriendsAsync()
    {
        if (ApiManager.Instance == null || NetworkManager.Instance.IsGuest) return;

        foreach (Transform child in friendListContent)
        {
            if (child.gameObject != textNoFriends.gameObject)
                Destroy(child.gameObject);
        }

        Debug.Log($"[MultiplayerUI] IsConnected: {NetworkManager.Instance.IsConnected}, Username: {GameData.Username}");
        var json = await ApiManager.Instance.GetOnlineFriendsAsync();
        Debug.Log($"[MultiplayerUI] Online friends response: '{json}'");
        if (string.IsNullOrEmpty(json)) return;

        var response = JsonUtility.FromJson<OnlineFriendsResponse>("{\"items\":" + json + "}");
        if (response == null || response.items == null || response.items.Length == 0)
        {
            textNoFriends.gameObject.SetActive(true);
            return;
        }

        textNoFriends.gameObject.SetActive(false);

        foreach (var username in response.items)
        {
            var row = Instantiate(friendRowPrefab, friendListContent);
            var nameText = row.GetComponentInChildren<TMP_Text>();
            if (nameText != null) nameText.text = username;

            var btn = row.GetComponentInChildren<Button>();
            if (btn != null)
            {
                string captured = username;
                btn.onClick.AddListener(async () => await InvitePlayerAsync(captured));
            }
        }
    }

    // Invitar a un jugador: crea la sala la primera vez y las siguientes invita a la misma
    // sala, hasta llenarla (#78). El anfitrión puede seguir invitando antes de iniciar.
    private async System.Threading.Tasks.Task InvitePlayerAsync(string toUsername)
    {
        if (_lobbyStarted) return;
        // Dentro de la sala de otro no se puede invitar.
        if (!string.IsNullOrEmpty(GameData.RoomId) && !GameData.IsHost) return;
        if (_pendingInvites.Contains(toUsername) || _roomPlayers.Contains(toUsername)) return;

        _lastInviteTarget = toUsername;
        _pendingInvites.Add(toUsername);
        GameData.RemoteUsername = toUsername;
        GameData.IsHost = true;
        string roomId = string.IsNullOrEmpty(GameData.RoomId) ? null : GameData.RoomId;
        RefreshLobby();
        await NetworkManager.Instance.SendInviteAsync(toUsername, roomId);
    }

    private async void OnSendInviteClicked()
    {
        string toUsername = inputFriendUsername.text.Trim();
        if (string.IsNullOrEmpty(toUsername)) return;

        buttonSendInvite.interactable = false;
        ShowStatus(LanguageManager.Get("mp.sendingInvite"));
        await InvitePlayerAsync(toUsername);
        buttonSendInvite.interactable = true;
    }

    private async void OnAddFriendClicked()
    {
        string username = inputFriendUsername.text.Trim();
        if (string.IsNullOrEmpty(username)) return;

        buttonAddFriend.interactable = false;
        ShowStatus(LanguageManager.Get("mp.sendingRequest"));
        var result = await ApiManager.Instance.SendFriendRequestAsync(username);
        var response = string.IsNullOrEmpty(result) ? null : JsonUtility.FromJson<FriendRequestResponse>(result);
        if (response != null && response.success)
        {
            await NetworkManager.Instance.SendFriendRequestSignalRAsync(username);
            ShowStatus(LanguageManager.Get("mp.requestSent"));
        }
        else
        {
            // Usuario que no existe, solicitud repetida, demasiados intentos...: el motivo, traducido.
            ShowStatus(LanguageManager.ServerError(response?.code, response?.message, "mp.requestError"));
        }
        buttonAddFriend.interactable = true;
    }

    private void OnFriendRequestReceived(string fromUsername)
    {
        _pendingFriendRequestFrom = fromUsername;
        textFriendRequestFrom.text = LanguageManager.Format("mp.friendRequest", fromUsername);
        friendRequestPanel.SetActive(true);
    }

    private async void OnAcceptFriendClicked()
    {
        friendRequestPanel.SetActive(false);
        var requester = await ApiManager.Instance.GetUserIdByUsernameAsync(_pendingFriendRequestFrom);
        if (requester != null)
            await ApiManager.Instance.AcceptFriendRequestAsync(requester.Value);
        _ = LoadOnlineFriendsAsync();
    }

    private void OnDeclineFriendClicked()
    {
        friendRequestPanel.SetActive(false);
    }

    private void OnInviteWaiting(string roomId)
    {
        _pendingRoomId = roomId;
        GameData.RoomId = roomId;
        ShowStatus(LanguageManager.Get("mp.waiting"), 10000);
        RefreshLobby();
    }

    private void OnInviteError(string code, string message)
    {
        if (!string.IsNullOrEmpty(_lastInviteTarget))
            _pendingInvites.Remove(_lastInviteTarget);
        ShowStatus(LanguageManager.ServerError(code, message, "server.playerOffline"));
        buttonSendInvite.interactable = true;
        RefreshLobby();
    }

    private void OnInviteDeclined(string username)
    {
        if (string.IsNullOrEmpty(username))
            _pendingInvites.Clear();
        else
            _pendingInvites.Remove(username);
        ShowStatus(LanguageManager.Get("mp.declined"));
        buttonSendInvite.interactable = true;
        RefreshLobby();
    }

    private void OnInviteReceived(string fromUsername, string roomId)
    {
        _pendingFromUsername = fromUsername;
        _pendingRoomId = roomId;
        textInviteFrom.text = LanguageManager.Format("mp.invited", fromUsername);
        receivePanel.SetActive(true);
    }

    // El anfitrión ha cancelado la invitación que teníamos pendiente (ha iniciado o se ha ido).
    private void OnInviteCancelled(string fromUsername, string roomId)
    {
        if (roomId == _pendingRoomId && !GameData.IsHost)
        {
            receivePanel.SetActive(false);
            _pendingRoomId = null;
            _pendingFromUsername = null;
        }
        ShowStatus(LanguageManager.Format("mp.inviteCancelled", fromUsername));
        RefreshLobby();
    }

    // El anfitrión se ha ido antes de empezar: la sala entera se cancela.
    private void OnRoomCancelled(string fromUsername, string roomId)
    {
        ShowStatus(LanguageManager.Format("mp.roomCancelled", fromUsername), 10000);
        ClearLobbyState();
        GameData.ClearCoopSession();
        RefreshLobby();
    }

    private void OnPlayerJoined(string username, int count, string character)
    {
        _pendingInvites.Remove(username);
        RefreshLobby();
    }

    private void OnRoomPlayers(string[] players)
    {
        _roomPlayers.Clear();
        if (players != null)
        {
            foreach (var player in players)
            {
                _roomPlayers.Add(player);
                _pendingInvites.Remove(player);
            }
        }
        RefreshLobby();
    }

    private void OnPlayerLeft(string username)
    {
        if (_roomPlayers.Remove(username))
            ShowStatus(LanguageManager.Format("mp.playerLeft", username));
        RefreshLobby();
    }

    private void OnRoomFull()
    {
        ShowStatus(LanguageManager.Get("mp.roomFull"));
        RefreshLobby();
    }

    private void OnLobbyStarted(string[] players)
    {
        _lobbyStarted = true;
        _pendingInvites.Clear();
        if (players != null && players.Length > 0)
        {
            _roomPlayers.Clear();
            _roomPlayers.AddRange(players);
        }
        ShowStatus(LanguageManager.Get("mp.lobbyStarted"), 10000);
        RefreshLobby();
    }

    private async void OnAcceptClicked()
    {
        receivePanel.SetActive(false);
        GameData.RoomId = _pendingRoomId;
        GameData.RemoteUsername = _pendingFromUsername;
        GameData.IsHost = false;
        ShowStatus(LanguageManager.Get("mp.waitingHost"), 10000);
        await NetworkManager.Instance.AcceptInviteAsync(_pendingRoomId);
        RefreshLobby();
    }

    private async void OnDeclineClicked()
    {
        receivePanel.SetActive(false);
        await NetworkManager.Instance.DeclineInviteAsync(_pendingFromUsername);
    }

    private void OnGameStart()
    {
        if (!string.IsNullOrEmpty(_pendingRoomId))
            GameData.RoomId = _pendingRoomId;
        if (_lobbyPanel != null) _lobbyPanel.SetActive(false);
        LevelManager.StartNewRun();
    }

    // ── Panel de sala (#78) ──────────────────────────────────────────────────

    private void ClearLobbyState()
    {
        _pendingInvites.Clear();
        _roomPlayers.Clear();
        _lastInviteTarget = null;
        _lobbyStarted = false;
        _pendingRoomId = null;
    }

    private async void OnStartGameClicked()
    {
        if (!GameData.IsHost || _lobbyStarted || _roomPlayers.Count < 2) return;
        _buttonStartGame.interactable = false;
        await NetworkManager.Instance.StartLobbyAsync(GameData.RoomId);
    }

    private async void OnCancelLobbyClicked()
    {
        string roomId = GameData.RoomId;
        ClearLobbyState();
        GameData.ClearCoopSession();
        RefreshLobby();
        if (!string.IsNullOrEmpty(roomId))
            await NetworkManager.Instance.LeaveRoomAsync(roomId);
    }

    private void RefreshLobby()
    {
        if (_lobbyPanel == null) return;

        bool show = _roomPlayers.Count > 0 || _pendingInvites.Count > 0;
        _lobbyPanel.SetActive(show);
        if (!show) return;

        _lobbyTitle.text = LanguageManager.Get("friends.room");

        var lines = new List<string>();
        foreach (var player in _roomPlayers)
            lines.Add(player + " - " + LanguageManager.Get("friends.inRoom"));
        foreach (var pending in _pendingInvites)
            lines.Add(pending + " - " + LanguageManager.Get("friends.pending"));
        _lobbyList.text = string.Join("\n", lines);

        // Iniciar: solo el anfitrión y con al menos 2 jugadores en la sala.
        _buttonStartGame.gameObject.SetActive(GameData.IsHost);
        _buttonStartGame.interactable = GameData.IsHost && !_lobbyStarted && _roomPlayers.Count >= 2;
        _textStartGame.text = LanguageManager.Get("friends.start");
        _textCancelLobby.text = LanguageManager.Get(GameData.IsHost ? "friends.cancel" : "friends.leave");
    }

    private void BuildLobbyPanel()
    {
        if (_lobbyPanel != null) return;

        var canvasGo = new GameObject("LobbyCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        _lobbyPanel = new GameObject("LobbyPanel", typeof(RectTransform), typeof(Image));
        _lobbyPanel.transform.SetParent(canvasGo.transform, false);
        var panelRect = _lobbyPanel.GetComponent<RectTransform>();
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0f);
        panelRect.pivot = new Vector2(0.5f, 0f);
        panelRect.anchoredPosition = new Vector2(0f, 24f);
        panelRect.sizeDelta = new Vector2(760f, 320f);
        _lobbyPanel.GetComponent<Image>().color = new Color(0.01f, 0.05f, 0.09f, 0.92f);

        // Etiquetas y botones en Orbitronio (solo letras minúsculas); nombres y estados en Roboto.
        TMP_FontAsset orbitron = buttonSendInvite != null
            ? buttonSendInvite.GetComponentInChildren<TMP_Text>()?.font
            : null;
        TMP_FontAsset roboto = textInviteStatus != null ? textInviteStatus.font : null;

        _lobbyTitle = MakeText(_lobbyPanel.transform, orbitron, 40f,
            new Vector2(0f, 1f), new Vector2(0f, -12f), new Vector2(760f, 52f));
        _lobbyList = MakeText(_lobbyPanel.transform, roboto, 32f,
            new Vector2(0f, 1f), new Vector2(0f, -70f), new Vector2(720f, 150f));
        _lobbyList.alignment = TextAlignmentOptions.Top;

        _buttonStartGame = MakeButton(_lobbyPanel.transform, orbitron,
            new Vector2(-190f, 18f), out _textStartGame);
        _buttonStartGame.onClick.AddListener(OnStartGameClicked);
        _buttonCancelLobby = MakeButton(_lobbyPanel.transform, orbitron,
            new Vector2(190f, 18f), out _textCancelLobby);
        _buttonCancelLobby.onClick.AddListener(OnCancelLobbyClicked);

        _lobbyPanel.SetActive(false);
    }

    private static TMP_Text MakeText(Transform parent, TMP_FontAsset font, float fontSize,
        Vector2 anchor, Vector2 anchoredPosition, Vector2 size)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, anchor.y);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;

        var text = go.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.fontSize = fontSize;
        text.color = new Color(0.75f, 0.95f, 1f, 1f);
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    private static Button MakeButton(Transform parent, TMP_FontAsset font,
        Vector2 anchoredPosition, out TMP_Text label)
    {
        var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = new Vector2(350f, 64f);
        go.GetComponent<Image>().color = new Color(0.03f, 0.16f, 0.22f, 0.95f);

        label = MakeText(go.transform, font, 32f, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(350f, 64f));
        var labelRect = label.rectTransform;
        labelRect.anchorMin = labelRect.anchorMax = new Vector2(0.5f, 0.5f);
        labelRect.pivot = new Vector2(0.5f, 0.5f);
        label.alignment = TextAlignmentOptions.Center;

        return go.GetComponent<Button>();
    }

    private async System.Threading.Tasks.Task RefreshFriendsLoopAsync(System.Threading.CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            await System.Threading.Tasks.Task.Delay(10000, token).ContinueWith(_ => { });
            if (!token.IsCancellationRequested)
                _ = LoadOnlineFriendsAsync();
        }
    }
}
