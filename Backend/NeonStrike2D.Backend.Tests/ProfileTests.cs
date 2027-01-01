using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace NeonStrike2D.Backend.Tests;

// Perfil editable (issue #110): nombre con validación, avatar del catálogo y mejores marcas.
public class ProfileTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory factory;

    public ProfileTests(ApiFactory factory) => this.factory = factory;

    private async Task<HttpClient> PlayerAsync(string name)
    {
        var username = name + Guid.NewGuid().ToString("N")[..8];
        var token = await factory.NewUserTokenAsync(username);
        var client = factory.ClientWithIp(ApiFactory.NewIp());
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return client;
    }

    private static async Task<JsonElement> ProfileAsync(HttpClient client) =>
        await client.GetFromJsonAsync<JsonElement>("/profile");

    private static async Task<(HttpStatusCode Status, JsonElement Body)> PutAsync(HttpClient client, object body)
    {
        var response = await client.PutAsJsonAsync("/profile", body);
        return (response.StatusCode, await response.Content.ReadFromJsonAsync<JsonElement>());
    }

    [Fact]
    public async Task SinSesion_NoHayPerfil()
    {
        var client = factory.ClientWithIp(ApiFactory.NewIp());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/profile")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PutAsJsonAsync("/profile", new { avatarId = "nyx-a" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/friends")).StatusCode);
    }

    [Fact]
    public async Task PerfilNuevo_AvatarDeSerieYSinMarcas()
    {
        var client = await PlayerAsync("Nuevo");
        var profile = await ProfileAsync(client);
        Assert.True(profile.GetProperty("success").GetBoolean());
        Assert.Equal("violet-a", profile.GetProperty("avatarId").GetString());
        Assert.Equal(0, profile.GetProperty("bestWave").GetInt32());
        Assert.Equal(0, profile.GetProperty("bestScore").GetInt32());
    }

    [Fact]
    public async Task CambiarNombreYAvatar_SeGuardaYElTokenNuevoVale()
    {
        var client = await PlayerAsync("Cambia");
        var newName = "Piloto" + Guid.NewGuid().ToString("N")[..8];

        var (status, body) = await PutAsync(client, new { username = newName, avatarId = "nyx-b" });
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(newName, body.GetProperty("username").GetString());
        Assert.Equal("nyx-b", body.GetProperty("avatarId").GetString());

        var profile = await ProfileAsync(client);
        Assert.Equal(newName, profile.GetProperty("username").GetString());
        Assert.Equal("nyx-b", profile.GetProperty("avatarId").GetString());

        // El nombre va dentro del token: el de la respuesta ya lleva el nuevo.
        var withNewToken = factory.ClientWithIp(ApiFactory.NewIp());
        withNewToken.DefaultRequestHeaders.Authorization = new("Bearer", body.GetProperty("token").GetString());
        var me = await withNewToken.GetFromJsonAsync<JsonElement>("/me");
        Assert.Equal(newName, me.GetProperty("username").GetString());
        Assert.Equal("nyx-b", me.GetProperty("avatarId").GetString());
    }

    [Fact]
    public async Task NombreCogidoAunqueCambieLaCapitalizacion_NoSeGuarda()
    {
        var other = await PlayerAsync("Dueno");
        var taken = (await ProfileAsync(other)).GetProperty("username").GetString()!;
        var client = await PlayerAsync("Quiere");
        var before = (await ProfileAsync(client)).GetProperty("username").GetString();

        var (status, body) = await PutAsync(client, new { username = taken.ToUpperInvariant(), avatarId = "atlas-a" });
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("USERNAME_TAKEN", body.GetProperty("code").GetString());

        // Ni el nombre ni el avatar de la misma petición se han guardado.
        var profile = await ProfileAsync(client);
        Assert.Equal(before, profile.GetProperty("username").GetString());
        Assert.Equal("violet-a", profile.GetProperty("avatarId").GetString());
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("nombre-demasiado-largo")]
    [InlineData("con espacios")]
    [InlineData("")]
    public async Task NombreFueraDeLaRegla_NoSeGuarda(string username)
    {
        var client = await PlayerAsync("Regla");
        var (status, body) = await PutAsync(client, new { username });
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("INVALID_USERNAME", body.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("inventado")]
    [InlineData("https://ejemplo.com/avatar.png")]
    [InlineData("violet-c")]
    [InlineData("")]
    public async Task AvatarFueraDelCatalogo_NoSeGuarda(string avatarId)
    {
        var client = await PlayerAsync("Avatar");
        var (status, body) = await PutAsync(client, new { avatarId });
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("INVALID_AVATAR", body.GetProperty("code").GetString());
        Assert.Equal("violet-a", (await ProfileAsync(client)).GetProperty("avatarId").GetString());
    }

    [Fact]
    public async Task CadaAvatarDelCatalogo_SePuedeElegir()
    {
        var client = await PlayerAsync("Todos");
        foreach (var avatarId in new[] { "violet-a", "violet-b", "cyrus-a", "cyrus-b", "atlas-a", "atlas-b", "nyx-a", "nyx-b" })
        {
            var (status, _) = await PutAsync(client, new { avatarId });
            Assert.Equal(HttpStatusCode.OK, status);
            Assert.Equal(avatarId, (await ProfileAsync(client)).GetProperty("avatarId").GetString());
        }
    }

    [Fact]
    public async Task SoloUnCampo_ElOtroSeQueda()
    {
        var client = await PlayerAsync("Parcial");
        var name = (await ProfileAsync(client)).GetProperty("username").GetString();

        await PutAsync(client, new { avatarId = "cyrus-b" });
        var profile = await ProfileAsync(client);
        Assert.Equal(name, profile.GetProperty("username").GetString());
        Assert.Equal("cyrus-b", profile.GetProperty("avatarId").GetString());

        // El propio nombre con otra capitalización no choca consigo mismo.
        var (status, _) = await PutAsync(client, new { username = name!.ToUpperInvariant() });
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("cyrus-b", (await ProfileAsync(client)).GetProperty("avatarId").GetString());
    }

    [Fact]
    public async Task Marcas_SalenDeLasPartidasGuardadas()
    {
        var client = await PlayerAsync("Marcas");
        await client.PostAsJsonAsync("/match/result", new { bestWave = 7, score = 4321 });
        await client.PostAsJsonAsync("/match/result", new { bestWave = 5, score = 9999 });

        var profile = await ProfileAsync(client);
        Assert.Equal(7, profile.GetProperty("bestWave").GetInt32());
        Assert.Equal(9999, profile.GetProperty("bestScore").GetInt32());
    }

    [Fact]
    public async Task RankingYAmigos_LlevanElAvatar()
    {
        var client = await PlayerAsync("Social");
        var friend = await PlayerAsync("Amigo");
        var friendName = (await ProfileAsync(friend)).GetProperty("username").GetString()!;
        await PutAsync(friend, new { avatarId = "atlas-b" });
        await PutAsync(client, new { avatarId = "cyrus-a" });
        await client.PostAsJsonAsync("/match/result", new { bestWave = 12, score = 98765 });

        var ranking = await factory.ClientWithIp(ApiFactory.NewIp()).GetFromJsonAsync<JsonElement>("/ranking");
        var myUsername = (await ProfileAsync(client)).GetProperty("username").GetString();
        var mine = ranking.EnumerateArray().First(r => r.GetProperty("username").GetString() == myUsername);
        Assert.Equal("cyrus-a", mine.GetProperty("avatarId").GetString());

        // Amistad aceptada: la lista nueva lleva avatar y estado; la vieja, solo nombres.
        await client.PostAsync($"/friends/request/{friendName}", null);
        var myName = (await ProfileAsync(client)).GetProperty("username").GetString();
        var myId = (await friend.GetFromJsonAsync<JsonElement>($"/users/{myName}")).GetProperty("userId").GetInt32();
        await friend.PostAsync($"/friends/accept/{myId}", null);

        var friends = await client.GetFromJsonAsync<JsonElement>("/friends");
        var entry = Assert.Single(friends.EnumerateArray().ToList());
        Assert.Equal(friendName, entry.GetProperty("username").GetString());
        Assert.Equal("atlas-b", entry.GetProperty("avatarId").GetString());
        Assert.False(entry.GetProperty("online").GetBoolean());
    }
}
