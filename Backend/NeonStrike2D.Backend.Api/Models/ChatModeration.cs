using System;

namespace NeonStrike2D.Backend.Api.Models;

// Bloqueo de chat (issue #209): Blocker no recibe mensajes de Blocked. Una fila por par.
public class UserBlock
{
    public int BlockerId { get; set; }
    public User Blocker { get; set; } = null!;
    public int BlockedId { get; set; }
    public User Blocked { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

// Reporte de un jugador (issue #209). Se revisa a mano: el estado lo cambia el equipo en la base
// de datos (Pending -> Reviewed / ActionTaken / Dismissed). No se guarda ningún mensaje del chat,
// solo el motivo elegido y el detalle opcional que escribe quien reporta. El reportado no recibe
// ningún aviso.
public class UserReport
{
    public int Id { get; set; }
    public int ReporterId { get; set; }
    public User Reporter { get; set; } = null!;
    public int ReportedId { get; set; }
    public User Reported { get; set; } = null!;
    // Motivo de una lista cerrada: harassment, spam, other (ver ChatRules).
    public string Reason { get; set; } = string.Empty;
    public string? Details { get; set; }
    public ReportStatus Status { get; set; } = ReportStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReviewedAt { get; set; }
}

public enum ReportStatus
{
    Pending,
    Reviewed,
    ActionTaken,
    Dismissed
}
