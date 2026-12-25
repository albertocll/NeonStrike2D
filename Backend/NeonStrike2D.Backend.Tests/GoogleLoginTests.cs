using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using NeonStrike2D.Backend.Api.Security;

namespace NeonStrike2D.Backend.Tests;

// Google de mentira: cada token de prueba devuelve la identidad que se le haya puesto.
public sealed class FakeGoogle : IGoogleTokenVerifier
{
    private readonly ConcurrentDictionary<string, GoogleIdentity> tokens = new();

    public bool IsConfigured => true;

    public string NewToken(string subject, string email, bool verified = true, string? name = "José Núñez")
    {
        var token = Guid.NewGuid().ToString();
        tokens[token] = new GoogleIdentity(subject, email, verified, name);
        return token;
    }

    public Task<GoogleIdentity?> VerifyAsync(string idToken) =>
        Task.FromResult(tokens.TryGetValue(idToken, out var identity) ? identity : null);
}

// Inicio de sesión con Google (issue #75): /auth/google y /me/username.
public class GoogleLoginTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory factory;

    public GoogleLoginTests(ApiFactory factory) => this.factory = factory;

    private static string NewId() => Guid.NewGuid().ToString("N")[..12];

    private HttpClient Client(string? token = null)
    {
        var client = factory.ClientWithIp(ApiFactory.NewIp());
        if (token != null) client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return client;
    }

    private async Task<(HttpStatusCode Status, JsonElement Body)> GoogleAsync(string idToken)
    {
        var response = await Client().PostAsJsonAsync("/auth/google", new { idToken });
        return (response.StatusCode, JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone());
    }

    [Fact]
    public async Task CuentaNueva_SeCreaConNombreValidoYLuegoSeReconoce()
    {
        var id = NewId();
        var (status, first) = await GoogleAsync(factory.Google.NewToken(id, id + "@gmail.com"));
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.True(first.GetProperty("isNewAccount").GetBoolean());
        Assert.True(AccountRules.IsValidUsername(first.GetProperty("username").GetString()!));
        Assert.Equal(HttpStatusCode.OK, (await Client(first.GetProperty("token").GetString()).GetAsync("/me")).StatusCode);

        var (_, second) = await GoogleAsync(factory.Google.NewToken(id, id + "@gmail.com"));
        Assert.False(second.GetProperty("isNewAccount").GetBoolean());
        Assert.Equal(first.GetProperty("userId").GetInt32(), second.GetProperty("userId").GetInt32());
    }

    [Fact]
    public async Task CuentaNueva_NoEntraConContrasena()
    {
        var email = NewId() + "@gmail.com";
        await GoogleAsync(factory.Google.NewToken(NewId(), email));
        var response = await Client().PostAsJsonAsync("/login", new { email, password = "loquesea123" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("USE_GOOGLE", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task CorreoYaRegistrado_SeVinculaYQuitaLaContrasenaSinVerificar()
    {
        var user = await factory.AddUserAsync("Vincula" + NewId()[..6], "contrasena_ajena");
        var oldToken = await factory.LoginAsync(user.Email, "contrasena_ajena");

        var (status, body) = await GoogleAsync(factory.Google.NewToken(NewId(), user.Email.ToUpperInvariant()));
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.False(body.GetProperty("isNewAccount").GetBoolean());
        Assert.Equal(user.Id, body.GetProperty("userId").GetInt32());

        Assert.Equal(HttpStatusCode.Unauthorized, (await Client(oldToken).GetAsync("/me")).StatusCode);
        var login = await Client().PostAsJsonAsync("/login", new { email = user.Email, password = "contrasena_ajena" });
        Assert.Equal(HttpStatusCode.BadRequest, login.StatusCode);
    }

    [Fact]
    public async Task CorreoVinculadoAOtraCuentaDeGoogle_SeRechaza()
    {
        var email = NewId() + "@gmail.com";
        await GoogleAsync(factory.Google.NewToken(NewId(), email));
        var (status, body) = await GoogleAsync(factory.Google.NewToken(NewId(), email));
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("GOOGLE_OTHER_ACCOUNT", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task TokenFalsoOCorreoSinVerificar_SeRechaza()
    {
        Assert.Equal("GOOGLE_INVALID_TOKEN", (await GoogleAsync("inventado")).Body.GetProperty("code").GetString());
        Assert.Equal("GOOGLE_INVALID_TOKEN", (await GoogleAsync("")).Body.GetProperty("code").GetString());
        var unverified = factory.Google.NewToken(NewId(), NewId() + "@gmail.com", verified: false);
        Assert.Equal("GOOGLE_EMAIL_NOT_VERIFIED", (await GoogleAsync(unverified)).Body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task VerificadorReal_RechazaBasuraYSinClienteEstaApagado()
    {
        static GoogleTokenVerifier With(string? id) => new(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Google:ClientId"] = id }).Build());
        Assert.False(With(null).IsConfigured);
        Assert.True(With("id").IsConfigured);
        Assert.Null(await With("id").VerifyAsync("esto.no.vale"));
    }

    [Fact]
    public async Task CambiarNombre_DevuelveTokenNuevoYRespetaLasReglas()
    {
        var token = await factory.NewUserTokenAsync("Antes" + NewId()[..6]);
        var name = "Luego" + NewId()[..6];

        var ok = await Client(token).PutAsJsonAsync("/me/username", new { username = name });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var newToken = JsonDocument.Parse(await ok.Content.ReadAsStringAsync()).RootElement.GetProperty("token").GetString();
        Assert.Contains(name, await (await Client(newToken).GetAsync("/me")).Content.ReadAsStringAsync());

        var other = await factory.NewUserTokenAsync("Otro" + NewId()[..6]);
        Assert.Contains("USERNAME_TAKEN", await (await Client(other).PutAsJsonAsync("/me/username", new { username = name.ToUpperInvariant() })).Content.ReadAsStringAsync());
        Assert.Contains("INVALID_USERNAME", await (await Client(other).PutAsJsonAsync("/me/username", new { username = "a b" })).Content.ReadAsStringAsync());
    }
}
