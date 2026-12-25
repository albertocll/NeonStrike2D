namespace NeonStrike2D.Backend.Api.Models;

public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    // Sube al cambiar la contraseña: los tokens con otra versión dejan de valer (issue #326).
    public int SessionVersion { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}