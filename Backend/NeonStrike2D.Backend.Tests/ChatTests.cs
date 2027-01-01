using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NeonStrike2D.Backend.Api.Data;
using NeonStrike2D.Backend.Api.Models;
using NeonStrike2D.Backend.Api.Security;

namespace NeonStrike2D.Backend.Tests;

// Chat entre amigos y moderación (issues #67 y #209): amistad y bloqueo se comprueban en el
// servidor, los mensajes no se guardan y el reportado no recibe ningún aviso.
public class ChatTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory factory;

    public ChatTests(ApiFactory factory) => this.factory = factory;

    private async Task<(User User, string Token)> NewUserAsync(string username)
    {
        var user = await factory.AddUserAsync(username, "contrasena_larga");
        return (user, await factory.LoginAsync(username, "contrasena_larga"));
    }

    private async Task MakeFriendsAsync(int a, int b)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Friendships.Add(new Friendship { RequesterId = a, AddresseeId = b, Status = FriendshipStatus.Accepted });
        await db.SaveChangesAsync();
    }

    private async Task<WsClient> ConnectAsync(string token, string registerAs)
    {
        var ws = await WsClient.ConnectAsync(factory, token);
        await ws.SendAsync("Register", registerAs);
        await ws.ReceiveTypeAsync("Registered");
        return ws;
    }

    private HttpClient ClientWithToken(string token)
    {
        var client = factory.ClientWithIp(ApiFactory.NewIp());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public void Clean_QuitaControlEInvisibleYRecorta()
    {
        Assert.Equal("hola amigo", ChatRules.Clean("  hola\u0007 \n\t amigo\u202e  "));
        Assert.Null(ChatRules.Clean(" \u0001\u200b "));
        Assert.Null(ChatRules.Clean(null));
        Assert.Equal(ChatRules.MaxMessageLength, ChatRules.Clean(new string('a', 400))!.Length);
    }

    [Fact]
    public void RateLimiter_DiezPorVentana()
    {
        var limiter = new ChatRateLimiter();
        var now = DateTime.UtcNow;
        for (int i = 0; i < ChatRateLimiter.MaxMessages; i++)
            Assert.True(limiter.TryAcquire(7, now));
        Assert.False(limiter.TryAcquire(7, now));
        Assert.True(limiter.TryAcquire(8, now)); // otro jugador no se ve afectado
        Assert.True(limiter.TryAcquire(7, now + ChatRateLimiter.Window));
    }

    [Fact]
    public async Task Amigos_SeEscribenYElRemitenteSaleDelToken()
    {
        var (ana, anaToken) = await NewUserAsync("ChatAna1");
        var (beto, betoToken) = await NewUserAsync("ChatBeto1");
        await MakeFriendsAsync(ana.Id, beto.Id);

        await using var anaWs = await ConnectAsync(anaToken, "NombreFalso1");
        await using var betoWs = await ConnectAsync(betoToken, "ChatBeto1");

        await anaWs.SendAsync("SendChatMessage", "ChatBeto1", "  hola\u0007 beto  ");
        var received = await betoWs.ReceiveTypeAsync("ChatMessageReceived");
        Assert.Equal("ChatAna1", received.GetProperty("fromUsername").GetString());
        Assert.Equal("hola beto", received.GetProperty("message").GetString());
        Assert.False(string.IsNullOrEmpty(received.GetProperty("timestamp").GetString()));

        var ack = await anaWs.ReceiveTypeAsync("ChatMessageSent");
        Assert.Equal("ChatBeto1", ack.GetProperty("toUsername").GetString());
    }

    [Fact]
    public async Task SinToken_NoPuedeUsarElChat()
    {
        await using var ws = await WsClient.ConnectAsync(factory);
        await ws.SendAsync("Register", "SinTokenChat");
        await ws.ReceiveTypeAsync("Registered");
        await ws.SendAsync("SendChatMessage", "ChatBeto1", "hola");
        var error = await ws.ReceiveTypeAsync("ChatError");
        Assert.Equal("CHAT_LOGIN_REQUIRED", error.GetProperty("code").GetString());
    }

    [Fact]
    public async Task NoAmigos_NoSeEntrega()
    {
        var (_, anaToken) = await NewUserAsync("ChatAna2");
        var (beto, betoToken) = await NewUserAsync("ChatBeto2");
        var (cora, coraToken) = await NewUserAsync("ChatCora2");
        await MakeFriendsAsync(cora.Id, beto.Id);

        await using var anaWs = await ConnectAsync(anaToken, "ChatAna2");
        await using var betoWs = await ConnectAsync(betoToken, "ChatBeto2");
        await using var coraWs = await ConnectAsync(coraToken, "ChatCora2");

        await anaWs.SendAsync("SendChatMessage", "ChatBeto2", "no somos amigos");
        var error = await anaWs.ReceiveTypeAsync("ChatError");
        Assert.Equal("CHAT_NOT_ALLOWED", error.GetProperty("code").GetString());

        // Lo primero que recibe Beto es el mensaje de su amiga Cora: el de Ana nunca llegó.
        await coraWs.SendAsync("SendChatMessage", "ChatBeto2", "hola de cora");
        var received = await betoWs.ReceiveTypeAsync("ChatMessageReceived");
        Assert.Equal("hola de cora", received.GetProperty("message").GetString());
    }

    [Fact]
    public async Task MensajeDemasiadoLargo_SeRechaza()
    {
        var (ana, anaToken) = await NewUserAsync("ChatAna3");
        var (beto, betoToken) = await NewUserAsync("ChatBeto3");
        await MakeFriendsAsync(ana.Id, beto.Id);
        await using var anaWs = await ConnectAsync(anaToken, "ChatAna3");
        await using var betoWs = await ConnectAsync(betoToken, "ChatBeto3");

        await anaWs.SendAsync("SendChatMessage", "ChatBeto3", new string('a', ChatRules.MaxMessageLength + 1));
        var error = await anaWs.ReceiveTypeAsync("ChatError");
        Assert.Equal("CHAT_TOO_LONG", error.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Bloquear_ImpideEscribirYDesbloquearLoPermite()
    {
        var (ana, anaToken) = await NewUserAsync("ChatAna4");
        var (beto, betoToken) = await NewUserAsync("ChatBeto4");
        await MakeFriendsAsync(ana.Id, beto.Id);
        await using var anaWs = await ConnectAsync(anaToken, "ChatAna4");
        await using var betoWs = await ConnectAsync(betoToken, "ChatBeto4");

        var betoHttp = ClientWithToken(betoToken);
        var block = await betoHttp.PostAsJsonAsync("/chat/block/ChatAna4", new { });
        Assert.Equal(HttpStatusCode.OK, block.StatusCode);

        var blocks = await betoHttp.GetFromJsonAsync<List<string>>("/chat/blocks");
        Assert.Contains("ChatAna4", blocks!);

        // Ana recibe el mismo error genérico que si no fueran amigos: no sabe que está bloqueada.
        await anaWs.SendAsync("SendChatMessage", "ChatBeto4", "hola?");
        var error = await anaWs.ReceiveTypeAsync("ChatError");
        Assert.Equal("CHAT_NOT_ALLOWED", error.GetProperty("code").GetString());

        // Y Beto tampoco puede escribir a Ana mientras dura el bloqueo.
        await betoWs.SendAsync("SendChatMessage", "ChatAna4", "hola");
        var error2 = await betoWs.ReceiveTypeAsync("ChatError");
        Assert.Equal("CHAT_NOT_ALLOWED", error2.GetProperty("code").GetString());

        var unblock = await betoHttp.DeleteAsync("/chat/block/ChatAna4");
        Assert.Equal(HttpStatusCode.OK, unblock.StatusCode);

        await anaWs.SendAsync("SendChatMessage", "ChatBeto4", "ya si");
        var received = await betoWs.ReceiveTypeAsync("ChatMessageReceived");
        Assert.Equal("ya si", received.GetProperty("message").GetString());
        await anaWs.ReceiveTypeAsync("ChatMessageSent");
    }

    [Fact]
    public async Task Reportar_GuardaPendienteSinAvisarAlReportado()
    {
        var (ana, anaToken) = await NewUserAsync("ChatAna5");
        var (beto, betoToken) = await NewUserAsync("ChatBeto5");
        await MakeFriendsAsync(ana.Id, beto.Id);
        await using var anaWs = await ConnectAsync(anaToken, "ChatAna5");
        await using var betoWs = await ConnectAsync(betoToken, "ChatBeto5");

        var anaHttp = ClientWithToken(anaToken);
        var report = await anaHttp.PostAsJsonAsync("/chat/report/ChatBeto5",
            new { reason = "harassment", details = "insultos\u0007 en el chat" });
        Assert.Equal(HttpStatusCode.OK, report.StatusCode);

        // Repetir el mismo reporte no crea otra fila.
        var again = await anaHttp.PostAsJsonAsync("/chat/report/ChatBeto5", new { reason = "spam" });
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var rows = await db.UserReports.Where(r => r.ReporterId == ana.Id && r.ReportedId == beto.Id).ToListAsync();
            var row = Assert.Single(rows);
            Assert.Equal("harassment", row.Reason);
            Assert.Equal("insultos en el chat", row.Details);
            Assert.Equal(ReportStatus.Pending, row.Status);
        }

        // Beto no recibe aviso alguno: lo primero que le llega es un mensaje normal de Ana.
        await anaWs.SendAsync("SendChatMessage", "ChatBeto5", "hola normal");
        var received = await betoWs.ReceiveTypeAsync("ChatMessageReceived");
        Assert.Equal("hola normal", received.GetProperty("message").GetString());
        await anaWs.ReceiveTypeAsync("ChatMessageSent");
    }

    [Fact]
    public async Task Reportar_MotivoInvalidoYUnoMismo_SeRechaza()
    {
        var (_, anaToken) = await NewUserAsync("ChatAna6");
        await NewUserAsync("ChatBeto6");
        var anaHttp = ClientWithToken(anaToken);

        var bad = await anaHttp.PostAsJsonAsync("/chat/report/ChatBeto6", new { reason = "porque_si" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        var self = await anaHttp.PostAsJsonAsync("/chat/report/ChatAna6", new { reason = "spam" });
        Assert.Equal(HttpStatusCode.BadRequest, self.StatusCode);

        var noSession = await factory.ClientWithIp(ApiFactory.NewIp())
            .PostAsJsonAsync("/chat/report/ChatBeto6", new { reason = "spam" });
        Assert.Equal(HttpStatusCode.Unauthorized, noSession.StatusCode);
    }

    [Fact]
    public async Task Velocidad_AlPasarseSeCorta()
    {
        var (ana, anaToken) = await NewUserAsync("ChatAna7");
        var (beto, betoToken) = await NewUserAsync("ChatBeto7");
        await MakeFriendsAsync(ana.Id, beto.Id);
        await using var anaWs = await ConnectAsync(anaToken, "ChatAna7");
        await using var betoWs = await ConnectAsync(betoToken, "ChatBeto7");

        for (int i = 0; i < ChatRateLimiter.MaxMessages; i++)
        {
            await anaWs.SendAsync("SendChatMessage", "ChatBeto7", "mensaje " + i);
            await anaWs.ReceiveTypeAsync("ChatMessageSent");
            await betoWs.ReceiveTypeAsync("ChatMessageReceived");
        }

        await anaWs.SendAsync("SendChatMessage", "ChatBeto7", "uno de mas");
        var error = await anaWs.ReceiveTypeAsync("ChatError");
        Assert.Equal("CHAT_RATE_LIMITED", error.GetProperty("code").GetString());
    }

    [Fact]
    public async Task GameHub_NoEstaExpuesto()
    {
        // El cliente usa el WebSocket /ws; el hub SignalR heredado no se mapea (issues
        // #67/#209): ni anónimo ni con sesión debe existir /gamehub.
        var anon = factory.ClientWithIp(ApiFactory.NewIp());
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync("/gamehub")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await anon.PostAsync("/gamehub/negotiate?negotiateVersion=1", null)).StatusCode);

        var (_, token) = await NewUserAsync("ChatAna11");
        var auth = ClientWithToken(token);
        Assert.Equal(HttpStatusCode.NotFound, (await auth.GetAsync("/gamehub")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await auth.PostAsync("/gamehub/negotiate?negotiateVersion=1", null)).StatusCode);
    }

    [Fact]
    public async Task Invitacion_Bloqueada_NoSeEntrega()
    {
        var (_, anaToken) = await NewUserAsync("ChatAna8");
        var (_, betoToken) = await NewUserAsync("ChatBeto8");
        var (_, coraToken) = await NewUserAsync("ChatCora8");
        await using var anaWs = await ConnectAsync(anaToken, "ChatAna8");
        await using var betoWs = await ConnectAsync(betoToken, "ChatBeto8");
        await using var coraWs = await ConnectAsync(coraToken, "ChatCora8");

        var block = await ClientWithToken(betoToken).PostAsJsonAsync("/chat/block/ChatAna8", new { });
        Assert.Equal(HttpStatusCode.OK, block.StatusCode);

        // Mismo error genérico que si Beto no estuviera conectado.
        await anaWs.SendAsync("SendInvite", "ChatAna8", "ChatBeto8");
        var error = await anaWs.ReceiveTypeAsync("InviteError");
        Assert.Equal("PLAYER_OFFLINE", error.GetProperty("code").GetString());

        // Lo primero que recibe Beto es la invitación de Cora: la de Ana nunca llegó.
        await coraWs.SendAsync("SendInvite", "ChatCora8", "ChatBeto8");
        var invite = await betoWs.ReceiveTypeAsync("InviteReceived");
        Assert.Equal("ChatCora8", invite.GetProperty("fromUsername").GetString());
        await coraWs.ReceiveTypeAsync("InviteWaiting");
    }

    [Fact]
    public async Task SolicitudAmistad_Bloqueada_NoSeEntregaEnNingunSentido()
    {
        var (_, anaToken) = await NewUserAsync("ChatAna9");
        var (_, betoToken) = await NewUserAsync("ChatBeto9");
        var (_, coraToken) = await NewUserAsync("ChatCora9");
        await using var anaWs = await ConnectAsync(anaToken, "ChatAna9");
        await using var betoWs = await ConnectAsync(betoToken, "ChatBeto9");
        await using var coraWs = await ConnectAsync(coraToken, "ChatCora9");

        var block = await ClientWithToken(betoToken).PostAsJsonAsync("/chat/block/ChatAna9", new { });
        Assert.Equal(HttpStatusCode.OK, block.StatusCode);

        await anaWs.SendAsync("SendFriendRequest", "NombreFalso9", "ChatBeto9");
        var error = await anaWs.ReceiveTypeAsync("FriendRequestError");
        Assert.Equal("PLAYER_OFFLINE", error.GetProperty("code").GetString());

        // Y al revés tampoco: quien bloqueó no puede avisar al bloqueado.
        await betoWs.SendAsync("SendFriendRequest", "ChatBeto9", "ChatAna9");
        var error2 = await betoWs.ReceiveTypeAsync("FriendRequestError");
        Assert.Equal("PLAYER_OFFLINE", error2.GetProperty("code").GetString());

        // Lo primero que recibe cada uno es el aviso de Cora, con su nombre real del token
        // aunque el mensaje diga otro: los avisos bloqueados nunca llegaron.
        await coraWs.SendAsync("SendFriendRequest", "NombreFalso9", "ChatBeto9");
        var received = await betoWs.ReceiveTypeAsync("FriendRequestReceived");
        Assert.Equal("ChatCora9", received.GetProperty("fromUsername").GetString());

        await coraWs.SendAsync("SendFriendRequest", "NombreFalso9", "ChatAna9");
        var received2 = await anaWs.ReceiveTypeAsync("FriendRequestReceived");
        Assert.Equal("ChatCora9", received2.GetProperty("fromUsername").GetString());
    }

    [Fact]
    public async Task SolicitudAmistad_SinToken_NoSeEntregaNiSuplanta()
    {
        var (_, betoToken) = await NewUserAsync("ChatBeto10");
        var (_, coraToken) = await NewUserAsync("ChatCora10");
        await using var betoWs = await ConnectAsync(betoToken, "ChatBeto10");
        await using var coraWs = await ConnectAsync(coraToken, "ChatCora10");

        await using var attacker = await WsClient.ConnectAsync(factory);
        await attacker.SendAsync("Register", "Atacante10");
        await attacker.ReceiveTypeAsync("Registered");

        // Sin token no vale decir que eres otra persona: error genérico y nada entregado.
        await attacker.SendAsync("SendFriendRequest", "ChatCora10", "ChatBeto10");
        var error = await attacker.ReceiveTypeAsync("FriendRequestError");
        Assert.Equal("PLAYER_OFFLINE", error.GetProperty("code").GetString());

        await coraWs.SendAsync("SendFriendRequest", "NombreFalso10", "ChatBeto10");
        var received = await betoWs.ReceiveTypeAsync("FriendRequestReceived");
        Assert.Equal("ChatCora10", received.GetProperty("fromUsername").GetString());
    }
}
