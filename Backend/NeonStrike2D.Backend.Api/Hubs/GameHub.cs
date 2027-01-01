using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using NeonStrike2D.Backend.Api.Data;
using NeonStrike2D.Backend.Api.Security;

namespace NeonStrike2D.Backend.Api.Hubs;

public class GameHub : Hub
{
    private readonly AppDbContext db;
    private readonly ChatRateLimiter chatLimiter;

    public GameHub(AppDbContext db, ChatRateLimiter chatLimiter)
    {
        this.db = db;
        this.chatLimiter = chatLimiter;
    }

    private static readonly Dictionary<string, List<string>> Rooms = new();
    private static readonly Dictionary<string, Dictionary<string, string>> RoomReady = new();
    public static readonly Dictionary<string, string> ConnectedUsers = new();

    public async Task Register(string username)
    {
        ConnectedUsers[username] = Context.ConnectionId;
        await Clients.Caller.SendAsync("Registered");
    }

    public async Task JoinRoom(string roomId, string username, string character = "Violet")
    {
        if (!Rooms.ContainsKey(roomId))
            Rooms[roomId] = new List<string>();

        var room = Rooms[roomId];

        if (room.Count >= 2)
        {
            await Clients.Caller.SendAsync("RoomFull");
            return;
        }

        room.Add(Context.ConnectionId);
        await Groups.AddToGroupAsync(Context.ConnectionId, roomId);
        await Clients.Group(roomId).SendAsync("PlayerJoined", username, room.Count, character);
    }

    public async Task PlayerReady(string roomId, string username, string character)
    {
        if (!RoomReady.ContainsKey(roomId))
            RoomReady[roomId] = new Dictionary<string, string>();

        RoomReady[roomId][username] = character;

        if (RoomReady[roomId].Count == 2)
        {
            var players = RoomReady[roomId].ToList();
            await Clients.Group(roomId).SendAsync(
                "GameStart",
                players[0].Key, players[0].Value,
                players[1].Key, players[1].Value
            );
            RoomReady.Remove(roomId);
        }
    }

    public async Task SendFriendRequest(string fromUsername, string toUsername)
    {
        if (!ConnectedUsers.TryGetValue(toUsername, out var targetConnectionId))
            return;

        await Clients.Client(targetConnectionId).SendAsync("FriendRequestReceived", fromUsername);
    }


    // Chat 1 a 1 entre amigos (issues #67 y #209), con las mismas reglas que el WebSocket que usa
    // el cliente: remitente del token, amistad aceptada, sin bloqueo en ningún sentido, límite de
    // longitud y de velocidad, y el mensaje no se guarda. El hub se mapea con autorización.
    public async Task SendChatMessage(string toUsername, string message)
    {
        if (!int.TryParse(Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var senderId))
        {
            await Clients.Caller.SendAsync("ChatError", ErrorCodes.ChatLoginRequired, "Inicia sesión para usar el chat.");
            return;
        }
        var fromUsername = Context.User?.FindFirst(ClaimTypes.Name)?.Value ?? string.Empty;

        var clean = ChatRules.Clean(message, int.MaxValue);
        if (clean == null) return;
        if (clean.Length > ChatRules.MaxMessageLength)
        {
            await Clients.Caller.SendAsync("ChatError", ErrorCodes.ChatTooLong,
                $"El mensaje es demasiado largo (máximo {ChatRules.MaxMessageLength} caracteres).");
            return;
        }
        if (!chatLimiter.TryAcquire(senderId))
        {
            await Clients.Caller.SendAsync("ChatError", ErrorCodes.ChatRateLimited, "Vas demasiado rápido. Espera unos segundos.");
            return;
        }

        var (recipient, errorCode) = await ChatRules.CheckCanMessageAsync(db, senderId, toUsername);
        if (recipient == null)
        {
            await Clients.Caller.SendAsync("ChatError", errorCode, "No puedes escribir a este jugador.");
            return;
        }
        if (!ConnectedUsers.TryGetValue(recipient.Username, out var targetConnectionId))
        {
            await Clients.Caller.SendAsync("ChatError", ErrorCodes.PlayerOffline, "El jugador no está conectado.");
            return;
        }

        var timestamp = DateTime.UtcNow.ToString("o");
        await Clients.Client(targetConnectionId).SendAsync("ChatMessageReceived", fromUsername, clean, timestamp);
        await Clients.Caller.SendAsync("ChatMessageSent", recipient.Username, clean, timestamp);
    }

    public async Task SendInvite(string fromUsername, string toUsername)
    {
        if (!ConnectedUsers.TryGetValue(toUsername, out var targetConnectionId))
        {
            await Clients.Caller.SendAsync("InviteError", "El jugador no está conectado.");
            return;
        }

        string roomId = $"{fromUsername}_{toUsername}_{DateTime.UtcNow.Ticks}";
        await Clients.Client(targetConnectionId).SendAsync("InviteReceived", fromUsername, roomId);
        await Clients.Caller.SendAsync("InviteWaiting", roomId);
    }

    public async Task AcceptInvite(string username, string roomId, string character = "Violet")
    {
        await JoinRoom(roomId, username, character);
    }

    public async Task DeclineInvite(string fromUsername)
    {
        if (ConnectedUsers.TryGetValue(fromUsername, out var connectionId))
            await Clients.Client(connectionId).SendAsync("InviteDeclined");
    }

    public async Task SendGameState(string roomId, string stateJson)
    {
        await Clients.OthersInGroup(roomId).SendAsync("ReceiveGameState", stateJson);
    }

    public async Task EndRound(string roomId, string winnerUsername)
    {
        await Clients.Group(roomId).SendAsync("RoundEnded", winnerUsername);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userToRemove = ConnectedUsers.FirstOrDefault(x => x.Value == Context.ConnectionId).Key;
        if (userToRemove != null)
            ConnectedUsers.Remove(userToRemove);

        foreach (var room in Rooms)
        {
            if (room.Value.Contains(Context.ConnectionId))
            {
                room.Value.Remove(Context.ConnectionId);
                await Clients.Group(room.Key).SendAsync("PlayerLeft");

                if (room.Value.Count == 0)
                {
                    Rooms.Remove(room.Key);
                    RoomReady.Remove(room.Key);
                }
                break;
            }
        }

        await base.OnDisconnectedAsync(exception);
    }
}