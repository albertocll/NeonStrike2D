namespace NeonStrike2D.Backend.Api.Models;

public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    // Nulo en las cuentas creadas con Google, que no tienen contraseña (issue #75).
    public string? PasswordHash { get; set; }

    // El "sub" del id_token de Google; nulo en las cuentas que nunca han entrado con Google (issue #75).
    public string? GoogleSubject { get; set; }

    // Sube al cambiar la contraseña: los tokens con otra versión dejan de valer (issue #326).
    public int SessionVersion { get; set; }

    // Saldo de diamantes (issue #201). Se cambia con DiamondRules.ChangeAsync.
    public int Diamonds { get; set; }

    // Verificación en dos pasos opcional (issue #200): desactivada por defecto, la activa el
    // jugador desde ajustes confirmando su contraseña. Con ella, el login con contraseña no
    // devuelve el JWT hasta introducir el código enviado por correo.
    public bool TwoFactorEnabled { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}