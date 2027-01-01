namespace NeonStrike2D.Backend.Api.Dtos;

public class GoogleLoginRequest
{
    public string IdToken { get; set; } = string.Empty;

    // Idioma del correo con el código 2FA si la cuenta lo tiene activado (issue #200): "en" o
    // cualquier otra cosa para español, igual que en el login con contraseña.
    public string? Language { get; set; }
}
