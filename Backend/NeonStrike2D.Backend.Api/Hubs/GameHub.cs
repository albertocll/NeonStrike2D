using Microsoft.AspNetCore.SignalR;

namespace NeonStrike2D.Backend.Api.Hubs;

// Nota: este hub SignalR no está mapeado en Program.cs; el transporte real es
// WebSocketHandler. Se mantiene al día con el límite de sala de la issue #78 por si se reactiva.
public class GameHub : Hub
{
    // Mismo límite configurable que WebSocketHandler: MAX_PLAYERS_PER_ROOM, defecto 4.
    public static int MaxPlayersPerRoom =>
        int.TryParse(Environment.GetEnvironmentVariable(WebSocketHandler.MaxPlayersSetting), out var value)
            ? Math.Clamp(value, 2, WebSocketHandler.DefaultMaxPlayersPerRoom)
            : WebSocketHandler.DefaultMaxPlayersPerRoom;

    private static readonly Dictionary<string, List<string>> Rooms = new();
    private static readonly Dictionary<string, Dictionary<string, string>> RoomReady = new();
    private static readonly Dictionary<string, string> ConnectionNames = new();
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

        if (room.Contains(Context.ConnectionId)) return;
        if (room.Count >= MaxPlayersPerRoom)
        {
            await Clients.Caller.SendAsync("RoomFull");
            return;
        }

        room.Add(Context.ConnectionId);
        ConnectionNames[Context.ConnectionId] = username;
        await Groups.AddToGroupAsync(Context.ConnectionId, roomId);
        await Clients.Group(roomId).SendAsync("PlayerJoined", username, room.Count, character);
    }

    public async Task PlayerReady(string roomId, string username, string character)
    {
        if (!RoomReady.ContainsKey(roomId))
            RoomReady[roomId] = new Dictionary<string, string>();

        RoomReady[roomId][username] = character;

        // GameStart solo cuando TODOS los de la sala están listos (mínimo 2), con la lista completa.
        if (Rooms.TryGetValue(roomId, out var room) && room.Count >= 2
            && room.All(id => ConnectionNames.TryGetValue(id, out var name) && RoomReady[roomId].ContainsKey(name)))
        {
            var players = room
                .Select(id => new { username = ConnectionNames[id], character = RoomReady[roomId][ConnectionNames[id]] })
                .ToList();
            await Clients.Group(roomId).SendAsync(
                "GameStart",
                players[0].username, players[0].character,
                players[1].username, players[1].character,
                players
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
                var leftName = ConnectionNames.TryGetValue(Context.ConnectionId, out var name) ? name : "";
                await Clients.Group(room.Key).SendAsync("PlayerLeft", leftName);

                if (room.Value.Count == 0)
                {
                    Rooms.Remove(room.Key);
                    RoomReady.Remove(room.Key);
                }
                break;
            }
        }

        ConnectionNames.Remove(Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }
}