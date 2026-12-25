using Google.Apis.Auth;

namespace NeonStrike2D.Backend.Api.Security;

public sealed record GoogleIdentity(string Subject, string? Email, bool EmailVerified, string? Name);

// Verifica el id_token de Google (issue #75). Con interfaz para que las pruebas no llamen a Google.
public interface IGoogleTokenVerifier
{
    bool IsConfigured { get; }

    // Identidad del token, o null si no es válido.
    Task<GoogleIdentity?> VerifyAsync(string idToken);
}

// Comprueba firma, caducidad, emisor y que el token es para nuestro ID de cliente web (Google__ClientId).
public sealed class GoogleTokenVerifier(IConfiguration config) : IGoogleTokenVerifier
{
    private readonly string? clientId = config["Google:ClientId"];

    public bool IsConfigured => !string.IsNullOrWhiteSpace(clientId);

    public async Task<GoogleIdentity?> VerifyAsync(string idToken)
    {
        try
        {
            var payload = await GoogleJsonWebSignature.ValidateAsync(idToken,
                new GoogleJsonWebSignature.ValidationSettings { Audience = new[] { clientId } });
            return new GoogleIdentity(payload.Subject, payload.Email, payload.EmailVerified, payload.Name ?? payload.GivenName);
        }
        // Un token mal formado también lanza errores de lectura. Si lo que falla es la conexión con Google, que suba.
        catch (Exception e) when (e is not (HttpRequestException or OperationCanceledException))
        {
            return null;
        }
    }
}
