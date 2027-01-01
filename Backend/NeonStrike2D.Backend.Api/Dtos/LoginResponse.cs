namespace NeonStrike2D.Backend.Api.Dtos;

public class LoginResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;

    // Avatar del perfil (issue #110), para enseñarlo sin pedir el perfil entero.
    public string AvatarId { get; set; } = string.Empty;

    // Solo en /auth/google: la cuenta se acaba de crear y el cliente ofrece elegir nombre (issue #75).
    public bool IsNewAccount { get; set; }

    // Código del error para que el cliente lo traduzca; vacío si todo va bien.
    public string? Code { get; set; }
}
