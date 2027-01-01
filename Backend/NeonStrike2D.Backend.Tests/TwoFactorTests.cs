using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NeonStrike2D.Backend.Api.Data;
using NeonStrike2D.Backend.Api.Security;

namespace NeonStrike2D.Backend.Tests;

// Verificación en dos pasos opcional (issue #200): login con código por correo, activar y
// desactivar confirmando la contraseña, y separación de propósitos con la recuperación (#199).
public class TwoFactorTests : IClassFixture<ApiFactory>
{
    private const string Password = "contrasena_larga";

    private readonly ApiFactory factory;

    public TwoFactorTests(ApiFactory factory) => this.factory = factory;

    private static string NewName(string prefix) => (prefix + Guid.NewGuid().ToString("N"))[..16];

    private HttpClient Client() => factory.ClientWithIp(ApiFactory.NewIp());

    private static async Task<JsonElement> BodyAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        var body = await BodyAsync(response);
        Assert.Equal(code, body.GetProperty("code").GetString());
        Assert.False(body.TryGetProperty("token", out var token) && !string.IsNullOrEmpty(token.GetString()));
    }

    private async Task<string> NewUserEmailAsync(string prefix, bool twoFactor = false)
    {
        var user = await factory.AddUserAsync(NewName(prefix), Password);
        if (twoFactor) await SetTwoFactorInDbAsync(user.Email, true);
        return user.Email;
    }

    private async Task SetTwoFactorInDbAsync(string email, bool enabled)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.SingleAsync(u => u.Email == email);
        user.TwoFactorEnabled = enabled;
        await db.SaveChangesAsync();
    }

    private async Task<bool> TwoFactorInDbAsync(string email)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Users.Where(u => u.Email == email).Select(u => u.TwoFactorEnabled).SingleAsync();
    }

    private Task<HttpResponseMessage> LoginAsync(string email, string password = Password) =>
        Client().PostAsJsonAsync("/login", new { email, password });

    private Task<HttpResponseMessage> VerifyAsync(string email, string code) =>
        Client().PostAsJsonAsync("/auth/login/verify-2fa", new { email, code });

    // Login con 2FA: devuelve el código que ha llegado por correo.
    private async Task<string> LoginAndGetCodeAsync(string email)
    {
        var response = await LoginAsync(email);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await BodyAsync(response);
        Assert.True(body.GetProperty("requiresTwoFactor").GetBoolean());
        Assert.Equal(string.Empty, body.GetProperty("token").GetString());
        var sent = await factory.Mailer.NextAsync(email);
        Assert.True(sent.TwoFactor);
        Assert.Matches("^[0-9]{6}$", sent.Code);
        return sent.Code;
    }

    private static string WrongCode(string code) => code == "000000" ? "111111" : "000000";

    private async Task<HttpStatusCode> MeStatusAsync(string token)
    {
        var client = Client();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (await client.GetAsync("/me")).StatusCode;
    }

    // ── Sin 2FA: igual que siempre ───────────────────────────────────────────

    [Fact]
    public async Task Sin2FA_LoginDevuelveJwtDirecto()
    {
        var email = await NewUserEmailAsync("Sin2fa");
        Assert.False(await TwoFactorInDbAsync(email)); // desactivado por defecto

        var response = await LoginAsync(email);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await BodyAsync(response);
        Assert.True(body.GetProperty("success").GetBoolean());
        Assert.False(body.GetProperty("requiresTwoFactor").GetBoolean());
        Assert.False(body.GetProperty("twoFactorEnabled").GetBoolean());
        var token = body.GetProperty("token").GetString();
        Assert.False(string.IsNullOrEmpty(token));
        Assert.Equal(HttpStatusCode.OK, await MeStatusAsync(token!));
    }

    // ── Con 2FA: sin código no hay JWT ───────────────────────────────────────

    [Fact]
    public async Task Con2FA_LoginNoDevuelveJwtYEnviaCodigo()
    {
        var email = await NewUserEmailAsync("Con2fa", twoFactor: true);

        var response = await LoginAsync(email);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await BodyAsync(response);
        Assert.False(body.GetProperty("success").GetBoolean());
        Assert.True(body.GetProperty("requiresTwoFactor").GetBoolean());
        Assert.True(body.GetProperty("twoFactorEnabled").GetBoolean());
        Assert.Equal(ErrorCodes.TwoFactorRequired, body.GetProperty("code").GetString());
        Assert.Equal(string.Empty, body.GetProperty("token").GetString());
        Assert.Equal(email, body.GetProperty("email").GetString());

        var sent = await factory.Mailer.NextAsync(email);
        Assert.True(sent.TwoFactor);
        Assert.Matches("^[0-9]{6}$", sent.Code);
    }

    [Fact]
    public async Task Con2FA_ContrasenaIncorrecta_NoEnviaCodigo()
    {
        var email = await NewUserEmailAsync("ClaveMal", twoFactor: true);
        await AssertErrorAsync(await LoginAsync(email, "otra_contrasena"),
            HttpStatusCode.BadRequest, ErrorCodes.BadCredentials);
        Assert.False(await factory.Mailer.ReceivesAnyAsync(email, TimeSpan.FromMilliseconds(500)));
    }

    [Fact]
    public async Task CodigoCorrecto_DevuelveJwtYSoloSirveUnaVez()
    {
        var email = await NewUserEmailAsync("Correcto", twoFactor: true);
        var code = await LoginAndGetCodeAsync(email);

        var response = await VerifyAsync(email, code);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await BodyAsync(response);
        Assert.True(body.GetProperty("success").GetBoolean());
        Assert.True(body.GetProperty("twoFactorEnabled").GetBoolean());
        var token = body.GetProperty("token").GetString();
        Assert.False(string.IsNullOrEmpty(token));
        Assert.Equal(HttpStatusCode.OK, await MeStatusAsync(token!));

        await AssertErrorAsync(await VerifyAsync(email, code), HttpStatusCode.BadRequest, ErrorCodes.CodeUsed);
    }

    [Fact]
    public async Task CodigoIncorrecto_NoDevuelveJwtYElBuenoSigueValiendo()
    {
        var email = await NewUserEmailAsync("Incorrecto", twoFactor: true);
        var code = await LoginAndGetCodeAsync(email);

        await AssertErrorAsync(await VerifyAsync(email, WrongCode(code)),
            HttpStatusCode.BadRequest, ErrorCodes.InvalidCode);
        await AssertErrorAsync(await VerifyAsync(email, "12ab56"),
            HttpStatusCode.BadRequest, ErrorCodes.InvalidCode);

        Assert.Equal(HttpStatusCode.OK, (await VerifyAsync(email, code)).StatusCode);
    }

    [Fact]
    public async Task CodigoCaducado_NoDevuelveJwt()
    {
        var email = await NewUserEmailAsync("Caducado", twoFactor: true);
        var code = await LoginAndGetCodeAsync(email);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var entry = await db.PasswordResetCodes.SingleAsync(c =>
                c.Purpose == PasswordResetRules.PurposeTwoFactorLogin &&
                c.EmailHash == PasswordResetRules.HashEmail(email));
            Assert.Equal(TimeSpan.FromMinutes(15), entry.ExpiresAt - entry.CreatedAt);
            Assert.NotEqual(code, entry.CodeHash); // solo se guarda el hash
            entry.ExpiresAt = DateTime.UtcNow.AddSeconds(-1);
            await db.SaveChangesAsync();
        }

        await AssertErrorAsync(await VerifyAsync(email, code), HttpStatusCode.BadRequest, ErrorCodes.CodeExpired);
    }

    [Fact]
    public async Task DemasiadosIntentos_InvalidaElCodigo()
    {
        var email = await NewUserEmailAsync("Intentos", twoFactor: true);
        var code = await LoginAndGetCodeAsync(email);
        var wrong = WrongCode(code);

        for (int i = 1; i < PasswordResetRules.MaxAttempts; i++)
            await AssertErrorAsync(await VerifyAsync(email, wrong), HttpStatusCode.BadRequest, ErrorCodes.InvalidCode);
        await AssertErrorAsync(await VerifyAsync(email, wrong), HttpStatusCode.BadRequest, ErrorCodes.TooManyAttempts);
        await AssertErrorAsync(await VerifyAsync(email, code), HttpStatusCode.BadRequest, ErrorCodes.TooManyAttempts);
    }

    [Fact]
    public async Task VerificarSinLoginPrevio_OConCorreoInexistente_CodigoIncorrecto()
    {
        var email = await NewUserEmailAsync("SinLogin", twoFactor: true);
        await AssertErrorAsync(await VerifyAsync(email, "123456"), HttpStatusCode.BadRequest, ErrorCodes.InvalidCode);
        await AssertErrorAsync(await VerifyAsync("nadie@prueba.com", "123456"), HttpStatusCode.BadRequest, ErrorCodes.InvalidCode);
        await AssertErrorAsync(await VerifyAsync(email, ""), HttpStatusCode.BadRequest, ErrorCodes.CodeRequired);
    }

    // ── Propósitos separados con la recuperación de contraseña ───────────────

    [Fact]
    public async Task CodigoDeRecuperacion_NoValeParaElLoginNiAlReves()
    {
        var email = await NewUserEmailAsync("Propositos", twoFactor: true);

        // Código de recuperación: no abre el login, pero sigue valiendo para cambiar la clave.
        Assert.Equal(HttpStatusCode.OK,
            (await Client().PostAsJsonAsync("/password/forgot", new { email })).StatusCode);
        var resetCode = (await factory.Mailer.NextAsync(email)).Code;
        await AssertErrorAsync(await VerifyAsync(email, resetCode), HttpStatusCode.BadRequest, ErrorCodes.InvalidCode);

        // Código de login: no cambia la contraseña.
        var loginCode = await LoginAndGetCodeAsync(email);
        var reset = await Client().PostAsJsonAsync("/password/reset",
            new { email, code = loginCode, newPassword = "clave_nueva_larga" });
        // Si los dos códigos coincidieran por azar el de recuperación valdría; en ese caso no hay nada que probar.
        if (loginCode != resetCode)
            Assert.Equal(HttpStatusCode.BadRequest, reset.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await VerifyAsync(email, loginCode)).StatusCode);
    }

    // ── Activar y desactivar exige la contraseña ─────────────────────────────

    private async Task<HttpResponseMessage> SetTwoFactorAsync(string token, bool enabled, string password)
    {
        var client = Client();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.PutAsJsonAsync("/me/two-factor", new { enabled, password });
    }

    [Fact]
    public async Task ActivarYDesactivar_ExigeLaContrasena()
    {
        var email = await NewUserEmailAsync("Ajustes");
        var token = (await BodyAsync(await LoginAsync(email))).GetProperty("token").GetString()!;

        // Sin sesión no se toca.
        var anonymous = await Client().PutAsJsonAsync("/me/two-factor", new { enabled = true, password = Password });
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        // Contraseña incorrecta o vacía: no se activa.
        await AssertErrorAsync(await SetTwoFactorAsync(token, true, "otra_contrasena"),
            HttpStatusCode.BadRequest, ErrorCodes.BadCredentials);
        await AssertErrorAsync(await SetTwoFactorAsync(token, true, ""),
            HttpStatusCode.BadRequest, ErrorCodes.BadCredentials);
        Assert.False(await TwoFactorInDbAsync(email));

        // Con la contraseña se activa y el login pasa a pedir código.
        var on = await SetTwoFactorAsync(token, true, Password);
        Assert.Equal(HttpStatusCode.OK, on.StatusCode);
        Assert.True((await BodyAsync(on)).GetProperty("twoFactorEnabled").GetBoolean());
        Assert.True(await TwoFactorInDbAsync(email));
        var code = await LoginAndGetCodeAsync(email);
        Assert.Equal(HttpStatusCode.OK, (await VerifyAsync(email, code)).StatusCode);

        // Desactivar también exige la contraseña.
        await AssertErrorAsync(await SetTwoFactorAsync(token, false, "otra_contrasena"),
            HttpStatusCode.BadRequest, ErrorCodes.BadCredentials);
        Assert.True(await TwoFactorInDbAsync(email));

        var off = await SetTwoFactorAsync(token, false, Password);
        Assert.Equal(HttpStatusCode.OK, off.StatusCode);
        Assert.False((await BodyAsync(off)).GetProperty("twoFactorEnabled").GetBoolean());
        Assert.False(await TwoFactorInDbAsync(email));

        // Y el login vuelve a dar el JWT directo.
        var body = await BodyAsync(await LoginAsync(email));
        Assert.False(body.GetProperty("requiresTwoFactor").GetBoolean());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("token").GetString()));
    }

    [Fact]
    public async Task Me_DevuelveElEstadoDel2FA()
    {
        var email = await NewUserEmailAsync("EstadoMe");
        var token = (await BodyAsync(await LoginAsync(email))).GetProperty("token").GetString()!;

        async Task<bool> MeTwoFactorAsync()
        {
            var client = Client();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var response = await client.GetAsync("/me");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await BodyAsync(response)).GetProperty("twoFactorEnabled").GetBoolean();
        }

        Assert.False(await MeTwoFactorAsync());
        Assert.Equal(HttpStatusCode.OK, (await SetTwoFactorAsync(token, true, Password)).StatusCode);
        Assert.True(await MeTwoFactorAsync());
    }
}
