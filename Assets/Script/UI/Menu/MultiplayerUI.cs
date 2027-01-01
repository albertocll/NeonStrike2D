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
    private ChatUI _chat;
    // Distintivos de mensajes sin leer por amigo (issue #67), recreados con cada lista.
    private readonly System.Collections.Generic.Dictionary<string, (GameObject badge, TMP_Text count)> _unreadBadges =
        new System.Collections.Generic.Dictionary<string, (GameObject, TMP_Text)>();

    private void Start()
    {
        buttonSendInvite.onClick.AddListener(OnSendInviteClicked);
        buttonAddFriend.onClick.AddListener(OnAddFriendClicked);
        buttonAccept.onClick.AddListener(OnAcceptClicked);
        buttonDecline.onClick.AddListener(OnDeclineClicked);
        buttonAcceptFriend.onClick.AddListener(OnAcceptFriendClicked);
        buttonDeclineFriend.onClick.AddListener(OnDeclineFriendClicked);

        // Panel de chat creado por código (issue #67), sin tocar la escena.
        _chat = gameObject.GetComponent<ChatUI>() ?? gameObject.AddComponent<ChatUI>();
        _chat.Init(buttonSendInvite);
        ChatSessionStore.Changed += OnChatStoreChanged;
    }

    private void OnDestroy()
    {
        ChatSessionStore.Changed -= OnChatStoreChanged;
    }

    private void OnChatStoreChanged(string username) => RefreshUnreadBadge(username);

    private void RefreshUnreadBadge(string username)
    {
        if (!_unreadBadges.TryGetValue(username, out var badge) || badge.badge == null) return;
        int unread = ChatSessionStore.Unread(username);
        badge.badge.SetActive(unread > 0);
        badge.count.text = unread > 9 ? "9+" : unread.ToString();
    }

    private void OnEnable()
    {
        if (NetworkManager.Instance == null) return;

        NetworkManager.Instance.OnInviteReceived += OnInviteReceived;
        NetworkManager.Instance.OnInviteWaiting += OnInviteWaiting;
        NetworkManager.Instance.OnInviteError += OnInviteError;
        NetworkManager.Instance.OnInviteDeclined += OnInviteDeclined;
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

        _unreadBadges.Clear();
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
                btn.onClick.AddListener(async () =>
                {
                    GameData.RemoteUsername = captured;
                    GameData.IsHost = true;
                    await NetworkManager.Instance.SendInviteAsync(captured);
                });

                // Botón de chat junto al de desafiar, con distintivo de sin leer (issue #67).
                if (nameText != null)
                    ((RectTransform)nameText.transform).sizeDelta = new Vector2(170f, 50f);
                var chatButton = MenuUiFactory.CloneButton(btn, row.transform, "ButtonChat", "chat.open",
                    new Vector2(120f, 40f), 26f, () => { if (_chat == null) { _chat = gameObject.AddComponent<ChatUI>(); _chat.Init(buttonSendInvite); } _chat.OpenChatWith(captured); });
                var badge = new GameObject("UnreadBadge", typeof(RectTransform));
                var badgeRect = (RectTransform)badge.transform;
                badgeRect.SetParent(chatButton.transform, false);
                badgeRect.anchorMin = badgeRect.anchorMax = new Vector2(1f, 1f);
                badgeRect.pivot = new Vector2(0.5f, 0.5f);
                badgeRect.anchoredPosition = Vector2.zero;
                badgeRect.sizeDelta = new Vector2(38f, 38f);
                badge.AddComponent<Image>().color = new Color(1f, 0.15f, 0.55f, 1f);
                var count = new GameObject("Count", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
                count.transform.SetParent(badge.transform, false);
                var settings = Resources.Load<NumberFontSettings>(NumberFontSettings.ResourcePath);
                if (settings != null && settings.NumberFont != null) count.font = settings.NumberFont;
                count.fontSize = 24f;
                count.enableAutoSizing = false;
                count.alignment = TextAlignmentOptions.Center;
                count.color = Color.white;
                count.raycastTarget = false;
                MenuUiFactory.Stretch(count.rectTransform);
                _unreadBadges[captured] = (badge, count);
                RefreshUnreadBadge(captured);
            }
        }
    }

    private async void OnSendInviteClicked()
    {
        string toUsername = inputFriendUsername.text.Trim();
        if (string.IsNullOrEmpty(toUsername)) return;

        buttonSendInvite.interactable = false;
        ShowStatus(LanguageManager.Get("mp.sendingInvite"));
        GameData.RemoteUsername = toUsername;
        GameData.IsHost = true;
        await NetworkManager.Instance.SendInviteAsync(toUsername);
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
    }

    private void OnInviteError(string code, string message)
    {
        ShowStatus(LanguageManager.ServerError(code, message, "server.playerOffline"));
        buttonSendInvite.interactable = true;
    }

    private void OnInviteDeclined()
    {
        ShowStatus(LanguageManager.Get("mp.declined"));
        buttonSendInvite.interactable = true;
    }

    private void OnInviteReceived(string fromUsername, string roomId)
    {
        _pendingFromUsername = fromUsername;
        _pendingRoomId = roomId;
        textInviteFrom.text = LanguageManager.Format("mp.invited", fromUsername);
        receivePanel.SetActive(true);
    }

    private async void OnAcceptClicked()
    {
        receivePanel.SetActive(false);
        GameData.RoomId = _pendingRoomId;
        GameData.RemoteUsername = _pendingFromUsername;
        GameData.IsHost = false;
        await NetworkManager.Instance.AcceptInviteAsync(_pendingRoomId);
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
        LevelManager.StartNewRun();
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