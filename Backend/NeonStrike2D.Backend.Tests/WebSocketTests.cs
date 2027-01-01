using Microsoft.Extensions.DependencyInjection;
using NeonStrike2D.Backend.Api.Data;
using NeonStrike2D.Backend.Api.Hubs;

namespace NeonStrike2D.Backend.Tests;

// Hallazgo 1: WebSocket con y sin token en los dos modos del ajuste, y salas ajenas.
public class WebSocketTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory factory;

    public WebSocketTests(ApiFactory factory) => this.factory = factory;

    [Fact]
    public async Task SinToken_ConAjusteApagado_FuncionaComoLa100()
    {
        await using var ws = await WsClient.ConnectAsync(factory);
        await ws.SendAsync("Register", "Jugador100");
        await ws.ReceiveTypeAsync("Registered");
        Assert.True(WebSocketHandler.IsUserOnline("Jugador100"));
    }

    [Fact]
    public async Task ConToken_ConAjusteApagado_ElNombreSaleDelToken()
    {
        var token = await factory.NewUserTokenAsync("Titular1");

        await using var ws = await WsClient.ConnectAsync(factory, token);
        await ws.SendAsync("Register", "Suplantado1");
        await ws.ReceiveTypeAsync("Registered");

        Assert.True(WebSocketHandler.IsUserOnline("Titular1"));
        Assert.False(WebSocketHandler.IsUserOnline("Suplantado1"));
    }

    [Fact]
    public async Task TokenInvalido_SeRechazaAunqueElAjusteEsteApagado()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => WsClient.ConnectAsync(factory, "token.que.no.vale"));
    }

    [Fact]
    public async Task SinToken_NoPuedeQuitarleElNombreAUnaConexionConToken()
    {
        var token = await factory.NewUserTokenAsync("Titular2");
        await using var owner = await WsClient.ConnectAsync(factory, token);
        await owner.SendAsync("Register", "x");
        await owner.ReceiveTypeAsync("Registered");

        await using var intruder = await WsClient.ConnectAsync(factory);
        await intruder.SendAsync("Register", "Titular2");
        await intruder.ReceiveTypeAsync("RegisterRejected");

        // Las invitaciones a Titular2 le siguen llegando al titular.
        await using var friend = await WsClient.ConnectAsync(factory);
        await friend.SendAsync("Register", "Amigo2");
        await friend.ReceiveTypeAsync("Registered");
        await friend.SendAsync("SendInvite", "Amigo2", "Titular2");
        var invite = await owner.ReceiveTypeAsync("InviteReceived");
        Assert.Equal("Amigo2", invite.GetProperty("fromUsername").GetString());
    }

    // Invitación y sala de dos jugadores como en la 1.0.0 (sin token).
    private async Task<(WsClient Host, WsClient Guest, string RoomId)> CreateRoomAsync(string hostName, string guestName)
    {
        var host = await WsClient.ConnectAsync(factory);
        await host.SendAsync("Register", hostName);
        await host.ReceiveTypeAsync("Registered");
        var guest = await WsClient.ConnectAsync(factory);
        await guest.SendAsync("Register", guestName);
        await guest.ReceiveTypeAsync("Registered");

        await host.SendAsync("SendInvite", hostName, guestName);
        var received = await guest.ReceiveTypeAsync("InviteReceived");
        var waiting = await host.ReceiveTypeAsync("InviteWaiting");
        var roomId = waiting.GetProperty("roomId").GetString()!;
        Assert.Equal(roomId, received.GetProperty("roomId").GetString());

        await host.SendAsync("JoinRoom", roomId, hostName, "Violet");
        await host.ReceiveTypeAsync("PlayerJoined");
        await guest.SendAsync("AcceptInvite", guestName, roomId, "Violet");
        var joined = await guest.ReceiveTypeAsync("PlayerJoined");
        Assert.Equal(2, joined.GetProperty("count").GetInt32());
        await host.ReceiveTypeAsync("PlayerJoined");
        return (host, guest, roomId);
    }

    [Fact]
    public async Task FlujoDeInvitacionDeLa100_SigueFuncionando()
    {
        var (host, guest, roomId) = await CreateRoomAsync("Anfitrion3", "Invitado3");
        await using var _ = host;
        await using var __ = guest;

        await host.SendAsync("PlayerReady", roomId, "Anfitrion3", "Violet");
        await guest.SendAsync("PlayerReady", roomId, "Invitado3", "Violet");
        await host.ReceiveTypeAsync("GameStart");
        await guest.ReceiveTypeAsync("GameStart");

        await host.SendAsync("SendGameState", roomId, "{\"x\":1}");
        var state = await guest.ReceiveTypeAsync("ReceiveGameState");
        Assert.Equal("{\"x\":1}", state.GetProperty("stateJson").GetString());

        await host.SendAsync("LevelComplete", roomId, "TheGrid");
        await host.ReceiveTypeAsync("LoadLevel");
        await guest.ReceiveTypeAsync("LoadLevel");
        await host.SendAsync("LevelLoaded", roomId, "TheGrid");
        await guest.SendAsync("LevelLoaded", roomId, "TheGrid");
        await host.ReceiveTypeAsync("LevelStart");
        await guest.ReceiveTypeAsync("LevelStart");
    }

    [Fact]
    public async Task SalaAjena_NoSePuedeOcuparNiEscribirEnElla()
    {
        var (host, guest, roomId) = await CreateRoomAsync("Anfitrion4", "Invitado4");
        await using var _ = host;
        await using var __ = guest;

        await using var intruder = await WsClient.ConnectAsync(factory);
        await intruder.SendAsync("Register", "Intruso4");
        await intruder.ReceiveTypeAsync("Registered");

        await intruder.SendAsync("JoinRoom", roomId, "Intruso4", "Violet");
        await intruder.ReceiveTypeAsync("JoinRejected");
        await intruder.SendAsync("AcceptInvite", "Intruso4", roomId, "Violet");
        await intruder.ReceiveTypeAsync("JoinRejected");

        // Nada de lo que mande el intruso llega a la sala: lo primero que recibe el invitado es lo del anfitrión.
        await intruder.SendAsync("SendGameState", roomId, "{\"trampa\":1}");
        await intruder.SendAsync("LevelComplete", roomId, "Sector7");
        await intruder.SendAsync("PlayerReady", roomId, "Intruso4", "Violet");
        await host.SendAsync("SendGameState", roomId, "{\"bueno\":1}");
        var state = await guest.ReceiveTypeAsync("ReceiveGameState");
        Assert.Equal("{\"bueno\":1}", state.GetProperty("stateJson").GetString());
    }

    [Fact]
    public async Task SalaInventada_NoSePuedeCrear()
    {
        await using var ws = await WsClient.ConnectAsync(factory);
        await ws.SendAsync("Register", "Solitario5");
        await ws.ReceiveTypeAsync("Registered");
        await ws.SendAsync("JoinRoom", "sala_inventada", "Solitario5", "Violet");
        await ws.ReceiveTypeAsync("JoinRejected");
    }

    [Fact]
    public async Task RechazarInvitacion_SoloElInvitado()
    {
        await using var host = await WsClient.ConnectAsync(factory);
        await host.SendAsync("Register", "Anfitrion6");
        await host.ReceiveTypeAsync("Registered");
        await using var guest = await WsClient.ConnectAsync(factory);
        await guest.SendAsync("Register", "Invitado6");
        await guest.ReceiveTypeAsync("Registered");
        await using var other = await WsClient.ConnectAsync(factory);
        await other.SendAsync("Register", "Otro6");
        await other.ReceiveTypeAsync("Registered");

        await host.SendAsync("SendInvite", "Anfitrion6", "Invitado6");
        await guest.ReceiveTypeAsync("InviteReceived");
        await host.ReceiveTypeAsync("InviteWaiting");

        // Un tercero no puede rechazar por el invitado: lo siguiente que recibe el anfitrión es el
        // error de su segunda invitación, y después el rechazo del invitado.
        await other.SendAsync("DeclineInvite", "Anfitrion6");
        await Task.Delay(200);
        await host.SendAsync("SendInvite", "Anfitrion6", "NadieConectado6");
        await host.ReceiveTypeAsync("InviteError");
        await guest.SendAsync("DeclineInvite", "Anfitrion6");
        await host.ReceiveTypeAsync("InviteDeclined");
    }

    [Fact]
    public async Task InvitacionAJugadorDesconectado_DevuelveCodigoYMensaje()
    {
        await using var ws = await WsClient.ConnectAsync(factory);
        await ws.SendAsync("Register", "Solitario7");
        await ws.ReceiveTypeAsync("Registered");
        await ws.SendAsync("SendInvite", "Solitario7", "NadieConectado7");
        var error = await ws.ReceiveTypeAsync("InviteError");
        Assert.Equal("PLAYER_OFFLINE", error.GetProperty("code").GetString());
        Assert.Equal("El jugador no está conectado.", error.GetProperty("message").GetString());
    }
}

// Cooperativo de 3-4 jugadores (issue #78): salas de 2, 3 y 4, quinto rechazado,
// ready parcial, inicio con pendientes y salida del anfitrión.
public class CoopRoomTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory factory;

    public CoopRoomTests(ApiFactory factory) => this.factory = factory;

    private async Task<WsClient> ConnectAsync(string name)
    {
        var ws = await WsClient.ConnectAsync(factory);
        await ws.SendAsync("Register", name);
        await ws.ReceiveTypeAsync("Registered");
        return ws;
    }

    // Anfitrión invita al primer invitado y los dos entran en la sala, como en el flujo de 2.
    private async Task<string> CreateRoomAsync(WsClient host, string hostName, WsClient guest, string guestName)
    {
        await host.SendAsync("SendInvite", hostName, guestName);
        await guest.ReceiveTypeAsync("InviteReceived");
        var waiting = await host.ReceiveTypeAsync("InviteWaiting");
        var roomId = waiting.GetProperty("roomId").GetString()!;

        await host.SendAsync("JoinRoom", roomId, hostName, "Violet");
        await host.ReceiveTypeAsync("PlayerJoined");
        await guest.SendAsync("AcceptInvite", guestName, roomId, "Cyrus");
        var joined = await guest.ReceiveTypeAsync("PlayerJoined");
        Assert.Equal(2, joined.GetProperty("count").GetInt32());
        await host.ReceiveTypeAsync("PlayerJoined");
        return roomId;
    }

    // El anfitrión invita a uno más a la misma sala y este acepta.
    private async Task InviteMoreAsync(WsClient host, string hostName, WsClient guest, string guestName,
        string roomId, params WsClient[] alreadyInRoom)
    {
        await host.SendAsync("SendInvite", hostName, guestName, roomId);
        await guest.ReceiveTypeAsync("InviteReceived");
        var waiting = await host.ReceiveTypeAsync("InviteWaiting");
        Assert.Equal(roomId, waiting.GetProperty("roomId").GetString());
        Assert.Equal(guestName, waiting.GetProperty("toUsername").GetString());

        await guest.SendAsync("AcceptInvite", guestName, roomId, "Nyx");
        var joined = await guest.ReceiveTypeAsync("PlayerJoined");
        Assert.Equal(alreadyInRoom.Length + 1, joined.GetProperty("count").GetInt32());
        Assert.Equal(4, joined.GetProperty("maxPlayers").GetInt32());
        foreach (var member in alreadyInRoom)
            await member.ReceiveTypeAsync("PlayerJoined");
    }

    // Si hubiera llegado un GameStart, estaría en la cola antes que este estado de prueba.
    private static async Task AssertNoGameStartAsync(WsClient sender, string roomId, params WsClient[] receivers)
    {
        await sender.SendAsync("SendGameState", roomId, "{\"probe\":1}");
        foreach (var receiver in receivers)
            await receiver.ReceiveTypeAsync("ReceiveGameState");
    }

    private static void AssertPlayers(System.Text.Json.JsonElement gameStart, params string[] expected)
    {
        Assert.Equal(expected.Length, gameStart.GetProperty("count").GetInt32());
        var players = gameStart.GetProperty("players");
        Assert.Equal(expected.Length, players.GetArrayLength());
        for (int i = 0; i < expected.Length; i++)
            Assert.Equal(expected[i], players[i].GetProperty("username").GetString());
        // Compatibilidad con el cliente de 2: user1/user2 son los dos primeros.
        Assert.Equal(expected[0], gameStart.GetProperty("user1").GetString());
        Assert.Equal(expected[1], gameStart.GetProperty("user2").GetString());
    }

    [Fact]
    public async Task SalaDeDos_CompatibilidadExacta()
    {
        await using var host = await ConnectAsync("Host78a");
        await using var guest = await ConnectAsync("Guest78a");
        var roomId = await CreateRoomAsync(host, "Host78a", guest, "Guest78a");

        await host.SendAsync("PlayerReady", roomId, "Host78a", "Violet");
        await guest.SendAsync("PlayerReady", roomId, "Guest78a", "Cyrus");
        var start = await host.ReceiveTypeAsync("GameStart");
        AssertPlayers(start, "Host78a", "Guest78a");
        Assert.Equal("Violet", start.GetProperty("char1").GetString());
        Assert.Equal("Cyrus", start.GetProperty("char2").GetString());
        await guest.ReceiveTypeAsync("GameStart");

        await guest.DisposeAsync();
        var left = await host.ReceiveTypeAsync("PlayerLeft");
        Assert.Equal("Guest78a", left.GetProperty("username").GetString());
    }

    [Fact]
    public async Task SalaDeTres_SinIniciarNoHayGameStartYAIniciarLlegaLaListaCompleta()
    {
        await using var host = await ConnectAsync("Host78b");
        await using var guest1 = await ConnectAsync("Guest78b1");
        await using var guest2 = await ConnectAsync("Guest78b2");
        var roomId = await CreateRoomAsync(host, "Host78b", guest1, "Guest78b1");
        await InviteMoreAsync(host, "Host78b", guest2, "Guest78b2", roomId, host, guest1);

        // Todos listos pero el anfitrión no ha iniciado: con 3 no basta el ready.
        await host.SendAsync("PlayerReady", roomId, "Host78b", "Violet");
        await guest1.SendAsync("PlayerReady", roomId, "Guest78b1", "Cyrus");
        await guest2.SendAsync("PlayerReady", roomId, "Guest78b2", "Nyx");
        await AssertNoGameStartAsync(host, roomId, guest1, guest2);

        await host.SendAsync("StartLobby", roomId);
        foreach (var member in new[] { host, guest1, guest2 })
            await member.ReceiveTypeAsync("LobbyStarted");
        var start = await host.ReceiveTypeAsync("GameStart");
        AssertPlayers(start, "Host78b", "Guest78b1", "Guest78b2");
        await guest1.ReceiveTypeAsync("GameStart");
        await guest2.ReceiveTypeAsync("GameStart");
    }

    [Fact]
    public async Task SalaDeCuatro_QuintoRechazadoYReadyParcialNoInicia()
    {
        await using var host = await ConnectAsync("Host78c");
        await using var guest1 = await ConnectAsync("Guest78c1");
        await using var guest2 = await ConnectAsync("Guest78c2");
        await using var guest3 = await ConnectAsync("Guest78c3");
        await using var fifth = await ConnectAsync("Guest78c4");
        var roomId = await CreateRoomAsync(host, "Host78c", guest1, "Guest78c1");
        await InviteMoreAsync(host, "Host78c", guest2, "Guest78c2", roomId, host, guest1);
        await InviteMoreAsync(host, "Host78c", guest3, "Guest78c3", roomId, host, guest1, guest2);

        await host.SendAsync("SendInvite", "Host78c", "Guest78c4", roomId);
        var error = await host.ReceiveTypeAsync("InviteError");
        Assert.Equal("ROOM_FULL", error.GetProperty("code").GetString());

        await host.SendAsync("StartLobby", roomId);
        foreach (var member in new[] { host, guest1, guest2, guest3 })
            await member.ReceiveTypeAsync("LobbyStarted");

        // Ready parcial (3 de 4): no hay GameStart hasta que el cuarto está listo.
        await host.SendAsync("PlayerReady", roomId, "Host78c", "Violet");
        await guest1.SendAsync("PlayerReady", roomId, "Guest78c1", "Cyrus");
        await guest2.SendAsync("PlayerReady", roomId, "Guest78c2", "Nyx");
        await AssertNoGameStartAsync(host, roomId, guest1, guest2, guest3);

        await guest3.SendAsync("PlayerReady", roomId, "Guest78c3", "Atlas");
        var start = await host.ReceiveTypeAsync("GameStart");
        AssertPlayers(start, "Host78c", "Guest78c1", "Guest78c2", "Guest78c3");
        foreach (var member in new[] { guest1, guest2, guest3 })
            await member.ReceiveTypeAsync("GameStart");
    }

    [Fact]
    public async Task SalaCompletaConPendientes_NoCabenMasInvitaciones()
    {
        await using var host = await ConnectAsync("Host78d");
        await using var guest1 = await ConnectAsync("Guest78d1");
        await using var guest2 = await ConnectAsync("Guest78d2");
        await using var guest3 = await ConnectAsync("Guest78d3");
        await using var guest4 = await ConnectAsync("Guest78d4");

        await host.SendAsync("SendInvite", "Host78d", "Guest78d1");
        await guest1.ReceiveTypeAsync("InviteReceived");
        var roomId = (await host.ReceiveTypeAsync("InviteWaiting")).GetProperty("roomId").GetString()!;
        await host.SendAsync("JoinRoom", roomId, "Host78d", "Violet");
        await host.ReceiveTypeAsync("PlayerJoined");

        // Dos pendientes más: anfitrión + 3 pendientes llenan la sala de 4.
        foreach (var (guest, name) in new[] { (guest2, "Guest78d2"), (guest3, "Guest78d3") })
        {
            await host.SendAsync("SendInvite", "Host78d", name, roomId);
            await guest.ReceiveTypeAsync("InviteReceived");
            await host.ReceiveTypeAsync("InviteWaiting");
        }

        await host.SendAsync("SendInvite", "Host78d", "Guest78d4", roomId);
        var error = await host.ReceiveTypeAsync("InviteError");
        Assert.Equal("ROOM_FULL", error.GetProperty("code").GetString());
    }

    [Fact]
    public async Task IniciarConDos_CancelaLaInvitacionPendiente()
    {
        await using var host = await ConnectAsync("Host78e");
        await using var guest1 = await ConnectAsync("Guest78e1");
        await using var guest2 = await ConnectAsync("Guest78e2");
        var roomId = await CreateRoomAsync(host, "Host78e", guest1, "Guest78e1");

        await host.SendAsync("SendInvite", "Host78e", "Guest78e2", roomId);
        await guest2.ReceiveTypeAsync("InviteReceived");
        await host.ReceiveTypeAsync("InviteWaiting");

        await host.SendAsync("StartLobby", roomId);
        var cancelled = await guest2.ReceiveTypeAsync("InviteCancelled");
        Assert.Equal(roomId, cancelled.GetProperty("roomId").GetString());
        await host.ReceiveTypeAsync("LobbyStarted");
        await guest1.ReceiveTypeAsync("LobbyStarted");

        await host.SendAsync("PlayerReady", roomId, "Host78e", "Violet");
        await guest1.SendAsync("PlayerReady", roomId, "Guest78e1", "Cyrus");
        AssertPlayers(await host.ReceiveTypeAsync("GameStart"), "Host78e", "Guest78e1");
        await guest1.ReceiveTypeAsync("GameStart");
    }

    [Fact]
    public async Task ReunirTres_DesplegandoPronto_NoArrancaHastaIniciarYPendienteCanceladoAlIniciarConDos()
    {
        await using var host = await ConnectAsync("Host78h");
        await using var guest1 = await ConnectAsync("Guest78h1");
        await using var guest2 = await ConnectAsync("Guest78h2");
        var roomId = await CreateRoomAsync(host, "Host78h", guest1, "Guest78h1");

        // El anfitrión está reuniendo a un tercero: la invitación queda pendiente.
        await host.SendAsync("SendInvite", "Host78h", "Guest78h2", roomId);
        await guest2.ReceiveTypeAsync("InviteReceived");
        await host.ReceiveTypeAsync("InviteWaiting");

        // Los dos de dentro despliegan pronto (ready antes de que acepte el tercero):
        // con un pendiente no hay auto-inicio a 2, hace falta el StartLobby del anfitrión.
        await host.SendAsync("PlayerReady", roomId, "Host78h", "Violet");
        await guest1.SendAsync("PlayerReady", roomId, "Guest78h1", "Cyrus");
        await AssertNoGameStartAsync(host, roomId, guest1);

        await host.SendAsync("StartLobby", roomId);
        var cancelled = await guest2.ReceiveTypeAsync("InviteCancelled");
        Assert.Equal(roomId, cancelled.GetProperty("roomId").GetString());
        await host.ReceiveTypeAsync("LobbyStarted");
        await guest1.ReceiveTypeAsync("LobbyStarted");
        AssertPlayers(await host.ReceiveTypeAsync("GameStart"), "Host78h", "Guest78h1");
        await guest1.ReceiveTypeAsync("GameStart");
    }

    [Fact]
    public async Task InvitadoSale_QuedanDosListosConPendiente_NoArrancaHastaIniciar()
    {
        await using var host = await ConnectAsync("Host78i");
        await using var guest1 = await ConnectAsync("Guest78i1");
        await using var guest2 = await ConnectAsync("Guest78i2");
        await using var guest3 = await ConnectAsync("Guest78i3");
        var roomId = await CreateRoomAsync(host, "Host78i", guest1, "Guest78i1");
        await InviteMoreAsync(host, "Host78i", guest2, "Guest78i2", roomId, host, guest1);

        await host.SendAsync("SendInvite", "Host78i", "Guest78i3", roomId);
        await guest3.ReceiveTypeAsync("InviteReceived");
        await host.ReceiveTypeAsync("InviteWaiting");

        await host.SendAsync("PlayerReady", roomId, "Host78i", "Violet");
        await guest1.SendAsync("PlayerReady", roomId, "Guest78i1", "Cyrus");
        await guest2.SendAsync("PlayerReady", roomId, "Guest78i2", "Nyx");

        // Se va un invitado y quedan 2 listos, pero con un pendiente tampoco se
        // auto-inicia al salir: sigue haciendo falta el StartLobby del anfitrión.
        await guest2.SendAsync("LeaveRoom", roomId);
        await host.ReceiveTypeAsync("PlayerLeft");
        await guest1.ReceiveTypeAsync("PlayerLeft");
        await AssertNoGameStartAsync(host, roomId, guest1);

        await host.SendAsync("StartLobby", roomId);
        var cancelled = await guest3.ReceiveTypeAsync("InviteCancelled");
        Assert.Equal(roomId, cancelled.GetProperty("roomId").GetString());
        await host.ReceiveTypeAsync("LobbyStarted");
        await guest1.ReceiveTypeAsync("LobbyStarted");
        AssertPlayers(await host.ReceiveTypeAsync("GameStart"), "Host78i", "Guest78i1");
        await guest1.ReceiveTypeAsync("GameStart");
    }

    [Fact]
    public async Task AnfitrionSale_CancelaPendientesYAvisaAAceptados()
    {
        await using var host = await ConnectAsync("Host78f");
        await using var guest1 = await ConnectAsync("Guest78f1");
        await using var guest2 = await ConnectAsync("Guest78f2");
        var roomId = await CreateRoomAsync(host, "Host78f", guest1, "Guest78f1");

        await host.SendAsync("SendInvite", "Host78f", "Guest78f2", roomId);
        await guest2.ReceiveTypeAsync("InviteReceived");
        await host.ReceiveTypeAsync("InviteWaiting");

        await host.DisposeAsync();
        await guest2.ReceiveTypeAsync("InviteCancelled");
        var cancelled = await guest1.ReceiveTypeAsync("RoomCancelled");
        Assert.Equal(roomId, cancelled.GetProperty("roomId").GetString());
    }

    [Fact]
    public async Task InvitadoSale_ElRestoPuedeIniciar()
    {
        await using var host = await ConnectAsync("Host78g");
        await using var guest1 = await ConnectAsync("Guest78g1");
        await using var guest2 = await ConnectAsync("Guest78g2");
        var roomId = await CreateRoomAsync(host, "Host78g", guest1, "Guest78g1");
        await InviteMoreAsync(host, "Host78g", guest2, "Guest78g2", roomId, host, guest1);

        await guest2.SendAsync("LeaveRoom", roomId);
        var leftHost = await host.ReceiveTypeAsync("PlayerLeft");
        Assert.Equal("Guest78g2", leftHost.GetProperty("username").GetString());
        await guest1.ReceiveTypeAsync("PlayerLeft");

        await host.SendAsync("StartLobby", roomId);
        await host.ReceiveTypeAsync("LobbyStarted");
        await guest1.ReceiveTypeAsync("LobbyStarted");
        await host.SendAsync("PlayerReady", roomId, "Host78g", "Violet");
        await guest1.SendAsync("PlayerReady", roomId, "Guest78g1", "Cyrus");
        AssertPlayers(await host.ReceiveTypeAsync("GameStart"), "Host78g", "Guest78g1");
        await guest1.ReceiveTypeAsync("GameStart");
    }
}

// Ajuste Security__RequireWebSocketAuth encendido.
public class WebSocketAuthRequiredTests : IClassFixture<ApiFactoryWithWebSocketAuth>
{
    private readonly ApiFactoryWithWebSocketAuth factory;

    public WebSocketAuthRequiredTests(ApiFactoryWithWebSocketAuth factory) => this.factory = factory;

    [Fact]
    public async Task SinToken_SeRechaza()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => WsClient.ConnectAsync(factory));
    }

    [Fact]
    public async Task TokenInvalido_SeRechaza()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => WsClient.ConnectAsync(factory, "token.que.no.vale"));
    }

    [Fact]
    public async Task ConToken_Conecta()
    {
        var token = await factory.NewUserTokenAsync("ConToken8");
        await using var ws = await WsClient.ConnectAsync(factory, token);
        await ws.SendAsync("Register", "ConToken8");
        await ws.ReceiveTypeAsync("Registered");
        Assert.True(WebSocketHandler.IsUserOnline("ConToken8"));
    }

    [Fact]
    public async Task TokenDeCuentaBorrada_SeRechaza()
    {
        var token = await factory.NewUserTokenAsync("Borrada9");
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Users.Remove(db.Users.Single(u => u.Username == "Borrada9"));
            await db.SaveChangesAsync();
        }
        await Assert.ThrowsAnyAsync<Exception>(() => WsClient.ConnectAsync(factory, token));
    }
}
