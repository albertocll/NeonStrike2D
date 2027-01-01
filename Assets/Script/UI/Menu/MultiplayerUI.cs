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

    private void Start()
    {
        buttonSendInvite.onClick.AddListener(OnSendInviteClicked);
        buttonAddFriend.onClick.AddListener(OnAddFriendClicked);
        buttonAccept.onClick.AddListener(OnAcceptClicked);
        buttonDecline.onClick.AddListener(OnDeclineClicked);
        buttonAcceptFriend.onClick.AddListener(OnAcceptFriendClicked);
        buttonDeclineFriend.onClick.AddListener(OnDeclineFriendClicked);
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

        foreach (Transform child in friendListContent)
        {
            if (child.gameObject != textNoFriends.gameObject)
                Destroy(child.gameObject);
        }

        Debug.Log($"[MultiplayerUI] IsConnected: {NetworkManager.Instance.IsConnected}, Username: {GameData.Username}");
        var friends = await LoadFriendsAsync();
        if (friends == null || friends.Count == 0)
        {
            textNoFriends.gameObject.SetActive(true);
            return;
        }

        textNoFriends.gameObject.SetActive(false);

        foreach (var friend in friends)
        {
            string username = friend.username;
            var row = Instantiate(friendRowPrefab, friendListContent);
            AddAvatar(row.transform, friend.avatarId);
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
            }
        }
    }

    // Amigos conectados con su avatar (issue #110). Si el servidor aún no tiene /friends, se
    // cae a la lista vieja de nombres y el avatar sale con el de serie.
    private async System.Threading.Tasks.Task<List<FriendDto>> LoadFriendsAsync()
    {
        var json = await ApiManager.Instance.GetFriendsAsync();
        if (!string.IsNullOrEmpty(json))
        {
            var response = JsonUtility.FromJson<FriendsResponse>("{\"items\":" + json + "}");
            if (response?.items != null)
                return new List<FriendDto>(response.items).FindAll(f => f.online);
        }

        json = await ApiManager.Instance.GetOnlineFriendsAsync();
        Debug.Log($"[MultiplayerUI] Online friends response: '{json}'");
        if (string.IsNullOrEmpty(json)) return null;
        var names = JsonUtility.FromJson<OnlineFriendsResponse>("{\"items\":" + json + "}");
        if (names?.items == null) return null;
        return new List<string>(names.items).ConvertAll(name => new FriendDto { username = name });
    }

    // Avatar a la izquierda del nombre, creado por código sin tocar el prefab de la fila.
    private static void AddAvatar(Transform row, string avatarId)
    {
        var image = new GameObject("Avatar", typeof(RectTransform)).AddComponent<Image>();
        image.transform.SetParent(row, false);
        image.transform.SetAsFirstSibling();
        image.raycastTarget = false;
        var layout = image.gameObject.AddComponent<LayoutElement>();
        layout.preferredWidth = 80f;
        layout.preferredHeight = 48f;
        layout.flexibleWidth = 0f;
        AvatarCatalog.Apply(image, avatarId);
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