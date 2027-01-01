namespace NeonStrike2D.Backend.Api.Dtos;

public class LoginResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;

    // Solo en /auth/google: la cuenta se acaba de crear y el cliente ofrece elegir nombre (issue #75).
    public bool IsNewAccount { get; set; }

    // Login con 2FA (issue #200): la contraseña era correcta pero falta el código del correo.
    // Success es false y Token va vacío hasta verificarlo en /auth/login/verify-2fa.
    public bool RequiresTwoFactor { get; set; }

    // Si la cuenta tiene el 2FA activado, para enseñar el ajuste en su estado real.
    public bool TwoFactorEnabled { get; set; }

    // Código del error para que el cliente lo traduzca; vacío si todo va bien.
    public string? Code { get; set; }
}
