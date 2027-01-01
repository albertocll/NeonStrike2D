namespace NeonStrike2D.Backend.Api.Dtos;

// Perfil del jugador (issue #110): nombre, avatar y mejores marcas. El token solo viene en el
// PUT, porque el nombre va dentro y al cambiarlo hay que estrenar uno.
public class ProfileResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? Code { get; set; }
    public string Username { get; set; } = string.Empty;
    public string AvatarId { get; set; } = string.Empty;
    public int BestWave { get; set; }
    public int BestScore { get; set; }
    public string Token { get; set; } = string.Empty;
}
