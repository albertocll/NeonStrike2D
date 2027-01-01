namespace NeonStrike2D.Backend.Api.Dtos;

// Cambio de perfil (issue #110). Campo nulo = se queda como está; campo con valor se valida
// en el servidor (nombre único y avatar del catálogo).
public class UpdateProfileRequest
{
    public string? Username { get; set; }
    public string? AvatarId { get; set; }
}
