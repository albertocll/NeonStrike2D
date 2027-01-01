using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using NeonStrike2D.Backend.Api.Data;
using NeonStrike2D.Backend.Api.Security;

namespace NeonStrike2D.Backend.Api.Hubs;

public static class WebSocketHandler
{
    // Ajuste Security__RequireWebSocketAuth: con true se rechaza la conexión sin token.
    // Apagado por defecto para que la 1.0.0 (que no manda token) siga funcionando.
    public const string RequireAuthSetting = "Security:RequireWebSocketAuth";

    // Una invitación sin usar deja de valer pasado este tiempo.
    private static readonly TimeSpan InviteLifetime = TimeSpan.FromMinutes(10);

    // Cooperativo de 3-4 jugadores (issue #78): límite de sala configurable con la variable
    // de entorno MAX_PLAYERS_PER_ROOM; por defecto 4 y nunca más, que el cliente solo tiene
    // cuatro puntos de aparición. Con 2 el comportamiento es el de siempre.
    public const string MaxPlayersSetting = "MAX_PLAYERS_PER_ROOM";
    public const int DefaultMaxPlayersPerRoom = 4;
    private static int maxPlayersPerRoom = DefaultMaxPlayersPerRoom;
    public static int MaxPlayersPerRoom => maxPlayersPerRoom;

    private static readonly ConcurrentDictionary<string, WebSocket> Connections = new();
    // Conexiones con token válido: su nombre sale del token, no de los mensajes.
    private static readonly ConcurrentDictionary<string, string> AuthenticatedNames = new();
    private static readonly ConcurrentDictionary<string, string> UsernameToId = new();
    private static readonly ConcurrentDictionary<string, List<string>> Rooms = new();
    // Por sala: nombre de cada conexión que ya ha entrado, en el orden de Rooms.
    private static readonly ConcurrentDictionary<string, Dictionary<string, string>> MemberNames = new();
    private static readonly ConcurrentDictionary<string, Dictionary<string, string>> RoomReady = new();
    // Salas en las que el anfitrión ya ha pulsado «iniciar» y salas con la partida empezada.
    private static readonly ConcurrentDictionary<string, byte> LobbyStartedRooms = new();
    private static readonly ConcurrentDictionary<string, byte> StartedRooms = new();
    // Por sala: escena del nivel siguiente y conexiones que ya la han cargado.
    private static readonly ConcurrentDictionary<string, (string Scene, HashSet<string> Loaded)> RoomLevelLoaded = new();
    // Salas creadas por SendInvite: solo pueden entrar el que invita y sus invitados (#78:
    // el anfitrión puede invitar a varios a la misma sala antes de iniciar).
    private static readonly ConcurrentDictionary<string, Invite> Invites = new();

    private sealed class Invite
    {
        public Invite(string inviterConnection, string inviterName)
        {
            InviterConnection = inviterConnection;
            InviterName = inviterName;
            CreatedAt = DateTime.UtcNow;
        }

        public string InviterConnection { get; }
        public string InviterName { get; }
        // Invitados que aún no han aceptado, por conexión.
        public HashSet<string> InviteeConnections { get; } = new();
        public Dictionary<string, string> InviteeNames { get; } = new();
        public DateTime CreatedAt { get; set; }
    }

    private enum TokenStatus { Missing, Invalid, Valid }

    public static async Task Handle(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        var (status, username) = await AuthenticateAsync(context);
        var config = context.RequestServices.GetRequiredService<IConfiguration>();
        bool requireAuth = config.GetValue<bool>(RequireAuthSetting);
        maxPlayersPerRoom = Math.Clamp(
            config.GetValue<int?>(MaxPlayersSetting) ?? DefaultMaxPlayersPerRoom, 2, DefaultMaxPlayersPerRoom);
        if (status == TokenStatus.Invalid || (status == TokenStatus.Missing && requireAuth))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        var ws = await context.WebSockets.AcceptWebSocketAsync();
        var connectionId = Guid.NewGuid().ToString();
        Connections[connectionId] = ws;
        if (username != null)
            AuthenticatedNames[connectionId] = username;

        try
        {
            var buffer = new byte[4096];
            while (ws.State == WebSocketState.Open)
            {
                var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    // Se contesta al cierre para que el cliente no se quede esperando.
                    await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
                    break;
                }

                var raw = Encoding.UTF8.GetString(buffer, 0, result.Count);
                await ProcessMessage(connectionId, raw);
            }
        }
        // Conexión cortada sin cierre (app cerrada, sin red...): se limpia igual.
        catch (WebSocketException) { }
        catch (IOException) { }
        catch (OperationCanceledException) { }
        finally
        {
            await HandleDisconnect(connectionId);
            Connections.TryRemove(connectionId, out _);
            AuthenticatedNames.TryRemove(connectionId, out _);
        }
    }

    // El cliente 1.0.1 manda el JWT del login en la cabecera Authorization (o en ?access_token=).
    // El nombre del jugador se toma de la base de datos: un token de una cuenta borrada no vale.
    private static async Task<(TokenStatus Status, string? Username)> AuthenticateAsync(HttpContext context)
    {
        string? token = null;
        var header = context.Request.Headers.Authorization.ToString();
        if (header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            token = header["Bearer ".Length..].Trim();
        else if (context.Request.Query.TryGetValue("access_token", out var queryToken))
            token = queryToken.ToString();

        if (string.IsNullOrEmpty(token)) return (TokenStatus.Missing, null);

        try
        {
            var options = context.RequestServices.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
                .Get(JwtBearerDefaults.AuthenticationScheme);
            var principal = new JwtSecurityTokenHandler().ValidateToken(token, options.TokenValidationParameters, out _);
            var db = context.RequestServices.GetRequiredService<AppDbContext>();
            var username = await SessionTokens.CurrentUsernameAsync(principal, db);
            return username == null ? (TokenStatus.Invalid, null) : (TokenStatus.Valid, username);
        }
        catch (Exception)
        {
            return (TokenStatus.Invalid, null);
        }
    }

    private static async Task ProcessMessage(string connectionId, string raw)
    {
        try
        {
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            var type = root.GetProperty("type").GetString();
            var args = root.TryGetProperty("args", out var argsEl)
                ? argsEl.EnumerateArray().Select(a => a.GetString()!).ToArray()
                : Array.Empty<string>();

            switch (type)
            {
                case "Register":
                    await OnRegister(connectionId, args[0]);
                    break;
                case "JoinRoom":
                    await OnJoinRoom(connectionId, args[0], args[1], args.Length > 2 ? args[2] : "Violet");
                    break;
                case "PlayerReady":
                    await OnPlayerReady(connectionId, args[0], args[1], args[2]);
                    break;
                case "SendInvite":
                    // Tercer argumento opcional: sala a la que se invita (#78). Sin él, sala nueva,
                    // como hacía el cliente de 2 jugadores.
                    await OnSendInvite(connectionId, args[0], args[1], args.Length > 2 ? args[2] : null);
                    break;
                case "StartLobby":
                    await OnStartLobby(connectionId, args[0]);
                    break;
                case "LeaveRoom":
                    await LeaveRoomInternal(connectionId, args[0]);
                    break;
                case "AcceptInvite":
                    await OnJoinRoom(connectionId, args[1], args[0], args.Length > 2 ? args[2] : "Violet");
                    break;
                case "DeclineInvite":
                    await OnDeclineInvite(connectionId, args[0]);
                    break;
                case "SendGameState":
                    await OnSendGameState(connectionId, args[0], args[1]);
                    break;
                case "SendFriendRequest":
                    await OnSendFriendRequest(connectionId, args[0], args[1]);
                    break;
                case "LevelComplete":
                    await OnLevelComplete(connectionId, args[0], args[1]);
                    break;
                case "LevelLoaded":
                    await OnLevelLoaded(connectionId, args[0], args[1]);
                    break;
            }
        }
        catch (Exception e)
        {
            Console.WriteLine($"[WebSocketHandler] Error procesando mensaje: {e.Message}");
        }
    }

    // Nombre del jugador de una conexión: el del token si lo trae; si no (1.0.0), el que dice el mensaje.
    private static string NameOf(string connectionId, string claimed) =>
        AuthenticatedNames.TryGetValue(connectionId, out var name) ? name : claimed;

    private static bool InRoom(string connectionId, string roomId)
    {
        if (!Rooms.TryGetValue(roomId, out var room)) return false;
        lock (room) return room.Contains(connectionId);
    }

    private static async Task OnRegister(string connectionId, string claimed)
    {
        var username = NameOf(connectionId, claimed);

        // Una conexión sin token no puede quitarle el nombre a una con token que sigue conectada.
        if (!AuthenticatedNames.ContainsKey(connectionId)
            && UsernameToId.TryGetValue(username, out var owner) && owner != connectionId
            && AuthenticatedNames.ContainsKey(owner) && Connections.ContainsKey(owner))
        {
            await Send(connectionId, new { type = "RegisterRejected" });
            return;
        }

        // Cada conexión responde a un solo nombre.
        foreach (var entry in UsernameToId.Where(x => x.Value == connectionId && x.Key != username).ToList())
            UsernameToId.TryRemove(entry);

        UsernameToId[username] = connectionId;
        await Send(connectionId, new { type = "Registered" });
    }

    // Nombres de los que ya están en la sala, en orden de entrada (el anfitrión, el primero).
    private static List<string> MemberNameList(string roomId)
    {
        if (!Rooms.TryGetValue(roomId, out var room)) return new List<string>();
        List<string> ids;
        lock (room) ids = room.ToList();
        if (!MemberNames.TryGetValue(roomId, out var names)) return new List<string>();
        lock (names)
            return ids.Where(names.ContainsKey).Select(id => names[id]).ToList();
    }

    private static string? MemberName(string connectionId, string roomId)
    {
        if (!MemberNames.TryGetValue(roomId, out var names)) return null;
        lock (names) return names.TryGetValue(connectionId, out var name) ? name : null;
    }

    private static void CleanupRoom(string roomId)
    {
        Rooms.TryRemove(roomId, out _);
        MemberNames.TryRemove(roomId, out _);
        RoomReady.TryRemove(roomId, out _);
        RoomLevelLoaded.TryRemove(roomId, out _);
        Invites.TryRemove(roomId, out _);
        LobbyStartedRooms.TryRemove(roomId, out _);
        StartedRooms.TryRemove(roomId, out _);
    }

    private static async Task OnJoinRoom(string connectionId, string roomId, string claimed, string character)
    {
        // Solo se entra en salas creadas por una invitación, y solo el que invita o un invitado.
        if (!Invites.TryGetValue(roomId, out var invite))
        {
            await Send(connectionId, new { type = "JoinRejected" });
            return;
        }
        bool invited;
        lock (invite)
            invited = invite.InviterConnection == connectionId || invite.InviteeConnections.Contains(connectionId);
        // Una vez que el anfitrión inicia, la sala se cierra a quien no estuviera dentro.
        if (!invited || ((LobbyStartedRooms.ContainsKey(roomId) || StartedRooms.ContainsKey(roomId))
                         && !InRoom(connectionId, roomId)))
        {
            await Send(connectionId, new { type = "JoinRejected" });
            return;
        }

        var room = Rooms.GetOrAdd(roomId, _ => new List<string>());
        int count;
        lock (room)
        {
            if (room.Contains(connectionId)) return;
            if (room.Count >= maxPlayersPerRoom)
            {
                count = -1;
            }
            else
            {
                room.Add(connectionId);
                count = room.Count;
            }
        }

        if (count < 0)
        {
            await Send(connectionId, new { type = "RoomFull" });
            return;
        }

        var username = NameOf(connectionId, claimed);
        var names = MemberNames.GetOrAdd(roomId, _ => new Dictionary<string, string>());
        lock (names) names[connectionId] = username;
        lock (invite)
        {
            invite.InviteeConnections.Remove(connectionId);
            invite.InviteeNames.Remove(connectionId);
        }
        await SendToRoom(roomId, new
        {
            type = "PlayerJoined",
            username,
            count,
            character,
            players = MemberNameList(roomId),
            maxPlayers = maxPlayersPerRoom
        });
    }

    private static async Task OnPlayerReady(string connectionId, string roomId, string claimed, string character)
    {
        if (!InRoom(connectionId, roomId)) return;

        // El nombre bueno es el de la sala: nadie puede marcar listo a otro.
        var username = MemberName(connectionId, roomId) ?? NameOf(connectionId, claimed);
        var ready = RoomReady.GetOrAdd(roomId, _ => new Dictionary<string, string>());
        lock (ready) ready[username] = character;

        await TryGameStart(roomId);
    }

    // Invitaciones de la sala que aún no se han aceptado.
    private static int PendingInviteCount(string roomId)
    {
        if (!Invites.TryGetValue(roomId, out var invite)) return 0;
        lock (invite) return invite.InviteeConnections.Count;
    }

    // Cancela las invitaciones pendientes de la sala y avisa a cada invitado.
    private static async Task CancelPendingInvitesAsync(string roomId)
    {
        if (!Invites.TryGetValue(roomId, out var invite)) return;
        List<string> pending;
        lock (invite)
        {
            pending = invite.InviteeConnections.ToList();
            invite.InviteeConnections.Clear();
            invite.InviteeNames.Clear();
        }
        foreach (var id in pending)
            await Send(id, new { type = "InviteCancelled", roomId, fromUsername = invite.InviterName });
    }

    // GameStart cuando TODOS los de la sala están listos. Con 3-4 hace falta además que el
    // anfitrión haya iniciado la sala (StartLobby); con 2 vale el flujo de siempre, sin lobby,
    // salvo que queden invitaciones pendientes: si el anfitrión está reuniendo a un tercero,
    // los dos primeros no pueden arrancar solos desplegando pronto, ni tampoco si un invitado
    // se va y quedan 2 listos con pendientes. En ese caso manda el StartLobby del anfitrión,
    // que cancela los pendientes y arranca con los que estén dentro.
    private static async Task TryGameStart(string roomId)
    {
        if (StartedRooms.ContainsKey(roomId)) return;
        var names = MemberNameList(roomId);
        if (names.Count < 2) return;
        if (!LobbyStartedRooms.ContainsKey(roomId)
            && (names.Count > 2 || PendingInviteCount(roomId) > 0)) return;
        if (!RoomReady.TryGetValue(roomId, out var ready)) return;

        List<object> players;
        lock (ready)
        {
            if (names.Any(name => !ready.ContainsKey(name))) return;
            players = names.Select(name => (object)new { username = name, character = ready[name] }).ToList();
        }
        if (!StartedRooms.TryAdd(roomId, 0)) return;

        // Al arrancar no queda ninguna invitación viva: los pendientes se cancelan aquí
        // aunque el inicio no haya venido de StartLobby.
        await CancelPendingInvitesAsync(roomId);

        // user1/char1/user2/char2 se quedan para el cliente de 2 jugadores; players lleva la
        // lista completa en orden de entrada.
        var first = names[0];
        var second = names[1];
        string firstChar, secondChar;
        lock (ready) { firstChar = ready[first]; secondChar = ready[second]; }
        await SendToRoom(roomId, new
        {
            type = "GameStart",
            user1 = first,
            char1 = firstChar,
            user2 = second,
            char2 = secondChar,
            players,
            count = names.Count
        });
        RoomReady.TryRemove(roomId, out _);
    }

    private static async Task OnSendInvite(string connectionId, string claimedFrom, string toUsername, string? roomIdArg)
    {
        var fromUsername = NameOf(connectionId, claimedFrom);

        if (!UsernameToId.TryGetValue(toUsername, out var targetId) || targetId == connectionId)
        {
            await Send(connectionId, new { type = "InviteError", message = "El jugador no está conectado.", code = ErrorCodes.PlayerOffline });
            return;
        }

        RemoveOldInvites();
        string roomId;
        Invite invite;
        if (!string.IsNullOrEmpty(roomIdArg))
        {
            // Invitar a alguien más a la sala que ya tiene el anfitrión (#78).
            roomId = roomIdArg;
            if (!Invites.TryGetValue(roomId, out invite!) || invite.InviterConnection != connectionId
                || LobbyStartedRooms.ContainsKey(roomId) || StartedRooms.ContainsKey(roomId))
            {
                await Send(connectionId, new { type = "InviteError", message = "La sala ya no acepta invitaciones.", code = ErrorCodes.RoomClosed });
                return;
            }
        }
        else
        {
            roomId = $"{fromUsername}_{toUsername}_{DateTime.UtcNow.Ticks}";
            invite = new Invite(connectionId, fromUsername);
            Invites[roomId] = invite;
        }

        string? error = null;
        string? errorCode = null;
        lock (invite)
        {
            bool alreadyMember = MemberName(targetId, roomId) != null;
            if (alreadyMember || invite.InviteeConnections.Contains(targetId))
            {
                error = "Ese jugador ya está en la sala o invitado.";
                errorCode = ErrorCodes.AlreadyInvited;
            }
            else
            {
                int members = 0;
                if (Rooms.TryGetValue(roomId, out var room))
                    lock (room) members = room.Count;
                // El anfitrión cuenta aunque aún no haya entrado en su propia sala.
                int hostSeat = MemberName(connectionId, roomId) == null ? 1 : 0;
                if (members + invite.InviteeConnections.Count + hostSeat >= maxPlayersPerRoom)
                {
                    error = "La sala está llena.";
                    errorCode = ErrorCodes.RoomFull;
                }
                else
                {
                    invite.InviteeConnections.Add(targetId);
                    invite.InviteeNames[targetId] = toUsername;
                    invite.CreatedAt = DateTime.UtcNow;
                }
            }
        }

        if (error != null)
        {
            await Send(connectionId, new { type = "InviteError", message = error, code = errorCode });
            return;
        }

        await Send(targetId, new { type = "InviteReceived", fromUsername, roomId });
        await Send(connectionId, new { type = "InviteWaiting", roomId, toUsername });
    }

    // El anfitrión inicia con los que hayan aceptado (mínimo 2 en total): se cancelan las
    // invitaciones pendientes y la sala se cierra.
    private static async Task OnStartLobby(string connectionId, string roomId)
    {
        if (!Invites.TryGetValue(roomId, out var invite) || invite.InviterConnection != connectionId) return;
        if (StartedRooms.ContainsKey(roomId)) return;
        if (MemberNameList(roomId).Count < 2) return;
        if (!LobbyStartedRooms.TryAdd(roomId, 0)) return;

        await CancelPendingInvitesAsync(roomId);

        await SendToRoom(roomId, new { type = "LobbyStarted", roomId, players = MemberNameList(roomId) });
        await TryGameStart(roomId);
    }

    // Solo un invitado puede rechazar, y solo una invitación que le hayan hecho.
    private static async Task OnDeclineInvite(string connectionId, string fromUsername)
    {
        var entry = Invites.FirstOrDefault(x =>
        {
            lock (x.Value) return x.Value.InviteeConnections.Contains(connectionId) && x.Value.InviterName == fromUsername;
        });
        if (entry.Value == null) return;
        var invite = entry.Value;

        string username;
        bool noPending;
        lock (invite)
        {
            username = invite.InviteeNames.TryGetValue(connectionId, out var name) ? name : "";
            invite.InviteeConnections.Remove(connectionId);
            invite.InviteeNames.Remove(connectionId);
            noPending = invite.InviteeConnections.Count == 0;
        }

        await Send(invite.InviterConnection, new { type = "InviteDeclined", username });

        if (noPending && !Rooms.ContainsKey(entry.Key))
            Invites.TryRemove(entry.Key, out _);
    }

    // Salir de una sala (LeaveRoom o desconexión). Si se va el anfitrión antes de empezar, la
    // sala se cancela entera: invitaciones pendientes canceladas y aviso a los que aceptaron.
    // Si se va un invitado, la partida sigue para el resto.
    private static async Task LeaveRoomInternal(string connectionId, string roomId)
    {
        if (!Rooms.TryGetValue(roomId, out var room)) return;

        var username = MemberName(connectionId, roomId) ?? "";
        List<string> remaining;
        lock (room)
        {
            if (!room.Remove(connectionId)) return;
            remaining = room.ToList();
        }
        if (MemberNames.TryGetValue(roomId, out var names))
            lock (names) names.Remove(connectionId);
        if (RoomReady.TryGetValue(roomId, out var ready))
            lock (ready) ready.Remove(username);

        bool isHost = Invites.TryGetValue(roomId, out var invite) && invite.InviterConnection == connectionId;
        if (isHost && !StartedRooms.ContainsKey(roomId))
        {
            await CancelPendingInvitesAsync(roomId);
            foreach (var id in remaining)
                await Send(id, new { type = "RoomCancelled", roomId, fromUsername = invite!.InviterName });
            CleanupRoom(roomId);
            return;
        }

        foreach (var id in remaining)
            await Send(id, new { type = "PlayerLeft", username });

        if (remaining.Count == 0)
        {
            CleanupRoom(roomId);
        }
        else
        {
            // Si se iba a esperar al que se ha ido, el resto sigue: nivel y/o inicio de partida.
            await TryStartLevel(roomId);
            await TryGameStart(roomId);
        }
    }

    private static async Task OnSendGameState(string connectionId, string roomId, string stateJson)
    {
        if (!Rooms.TryGetValue(roomId, out var room)) return;

        List<string> others;
        lock (room)
        {
            if (!room.Contains(connectionId)) return;
            others = room.Where(id => id != connectionId).ToList();
        }

        foreach (var id in others)
            await Send(id, new { type = "ReceiveGameState", stateJson });
    }

    // El anfitrion avisa de que ha muerto su jefe: los dos clientes cargan el nivel siguiente.
    private static async Task OnLevelComplete(string connectionId, string roomId, string scene)
    {
        if (!InRoom(connectionId, roomId)) return;

        RoomLevelLoaded[roomId] = (scene, new HashSet<string>());
        await SendToRoom(roomId, new { type = "LoadLevel", scene });
    }

    // Igual que PlayerReady/GameStart: con el aviso de todos los de la sala se manda LevelStart.
    private static async Task OnLevelLoaded(string connectionId, string roomId, string scene)
    {
        if (!InRoom(connectionId, roomId)) return;
        if (!RoomLevelLoaded.TryGetValue(roomId, out var level) || level.Scene != scene) return;

        lock (level.Loaded)
            level.Loaded.Add(connectionId);

        await TryStartLevel(roomId);
    }

    private static async Task TryStartLevel(string roomId)
    {
        if (!Rooms.TryGetValue(roomId, out var room)) return;
        if (!RoomLevelLoaded.TryGetValue(roomId, out var level)) return;

        List<string> members;
        lock (room) members = room.ToList();

        bool allLoaded;
        lock (level.Loaded)
            allLoaded = members.All(level.Loaded.Contains);

        if (allLoaded && RoomLevelLoaded.TryRemove(roomId, out _))
            await SendToRoom(roomId, new { type = "LevelStart", scene = level.Scene });
    }

    private static async Task OnSendFriendRequest(string connectionId, string claimedFrom, string toUsername)
    {
        var fromUsername = NameOf(connectionId, claimedFrom);
        if (UsernameToId.TryGetValue(toUsername, out var targetId))
            await Send(targetId, new { type = "FriendRequestReceived", fromUsername });
    }

    private static async Task HandleDisconnect(string connectionId)
    {
        var username = UsernameToId.FirstOrDefault(x => x.Value == connectionId).Key ?? "";
        foreach (var entry in UsernameToId.Where(x => x.Value == connectionId).ToList())
            UsernameToId.TryRemove(entry);

        // Invitaciones pendientes que tenía: el anfitrión lo ve como un rechazo.
        foreach (var entry in Invites.ToList())
        {
            bool wasPending;
            lock (entry.Value)
            {
                wasPending = entry.Value.InviteeConnections.Remove(connectionId);
                entry.Value.InviteeNames.Remove(connectionId);
            }
            if (wasPending)
                await Send(entry.Value.InviterConnection, new { type = "InviteDeclined", username });
        }

        // Salas suyas en las que aún no había entrado: se cancelan las invitaciones.
        foreach (var entry in Invites.Where(x => x.Value.InviterConnection == connectionId
                                                 && !InRoom(connectionId, x.Key)).ToList())
        {
            List<string> pending;
            lock (entry.Value)
            {
                pending = entry.Value.InviteeConnections.ToList();
                entry.Value.InviteeConnections.Clear();
                entry.Value.InviteeNames.Clear();
            }
            foreach (var id in pending)
                await Send(id, new { type = "InviteCancelled", roomId = entry.Key, fromUsername = entry.Value.InviterName });
            if (!Rooms.ContainsKey(entry.Key))
                Invites.TryRemove(entry.Key, out _);
        }

        foreach (var roomId in Rooms.Keys.ToList())
            await LeaveRoomInternal(connectionId, roomId);
    }

    private static void RemoveOldInvites()
    {
        var limit = DateTime.UtcNow - InviteLifetime;
        foreach (var entry in Invites.Where(x => x.Value.CreatedAt < limit && !Rooms.ContainsKey(x.Key)).ToList())
            Invites.TryRemove(entry);
    }

    private static async Task Send(string connectionId, object message)
    {
        if (!Connections.TryGetValue(connectionId, out var ws)) return;
        if (ws.State != WebSocketState.Open) return;

        var json = JsonSerializer.Serialize(message);
        var bytes = Encoding.UTF8.GetBytes(json);
        try
        {
            await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);
        }
        catch (WebSocketException) { }
    }

    private static async Task SendToRoom(string roomId, object message)
    {
        if (!Rooms.TryGetValue(roomId, out var room)) return;

        List<string> members;
        lock (room) members = room.ToList();

        foreach (var id in members)
            await Send(id, message);
    }

    public static bool IsUserOnline(string username) => UsernameToId.ContainsKey(username);
    public static List<string> GetOnlineUsers() => UsernameToId.Keys.ToList();

    // Cuenta borrada (issue #280): deja de salir en línea al momento y se cierra su conexión.
    // Solo se envía el cierre: el bucle de Handle recibe la respuesta del cliente y limpia la sala.
    public static async Task DisconnectUserAsync(string username)
    {
        if (!UsernameToId.TryRemove(username, out var connectionId)) return;
        if (!Connections.TryGetValue(connectionId, out var ws) || ws.State != WebSocketState.Open) return;

        try
        {
            await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Cuenta borrada", CancellationToken.None);
        }
        catch (ObjectDisposedException) { }
        catch (WebSocketException) { }
    }
}
