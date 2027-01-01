namespace NeonStrike2D.Backend.Api.Dtos;

// Verificación en dos pasos (issue #200).
public class VerifyTwoFactorRequest
{
    // Correo de la cuenta (el que devuelve el estado intermedio del login) o nombre de usuario.
    public string Email { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}

public class SetTwoFactorRequest
{
    public bool Enabled { get; set; }

    // Activar y desactivar exigen confirmar la contraseña de la cuenta.
    public string Password { get; set; } = string.Empty;
}
