namespace NeonStrike2D.Backend.Api.Dtos;

// Reporte desde el chat (issue #209): motivo de lista cerrada y detalle opcional.
public class ChatReportRequest
{
    public string? Reason { get; set; }
    public string? Details { get; set; }
}
