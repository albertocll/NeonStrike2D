namespace NeonStrike2D.Backend.Api.Dtos;

public class LoginRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;

    // Idioma del correo con el código 2FA (issue #200): "en" para inglés; otro valor, español.
    public string? Language { get; set; }
}