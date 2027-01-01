using System.Collections.Concurrent;
using System.Text;
using Microsoft.EntityFrameworkCore;
using NeonStrike2D.Backend.Api.Data;
using NeonStrike2D.Backend.Api.Models;

namespace NeonStrike2D.Backend.Api.Security;

// Reglas del chat entre amigos (issues #67 y #209). Los mensajes no se guardan en ningún sitio:
// solo se reenvían al amigo conectado si se cumplen todas las reglas.
public static class ChatRules
{
    // Mismo límite en el cliente (TMP_InputField.characterLimit).
    public const int MaxMessageLength = 300;
    public const int MaxReportDetailsLength = 500;

    public static readonly string[] ReportReasons = { "harassment", "spam", "other" };

    // Deja el texto listo para enseñar: sin caracteres de control ni de formato invisibles,
    // espacios seguidos en uno solo y recortado al límite. Null si no queda nada que enviar.
    public static string? Clean(string? message, int maxLength = MaxMessageLength)
    {
        if (string.IsNullOrEmpty(message)) return null;

        var builder = new StringBuilder(message.Length);
        bool lastWasSpace = true; // recorta también el principio
        foreach (var c in message)
        {
            if (char.IsWhiteSpace(c))
            {
                if (!lastWasSpace) builder.Append(' ');
                lastWasSpace = true;
                continue;
            }
            // Control, marcas de dirección (bidi) y caracteres de ancho cero: fuera.
            if (char.IsControl(c) || c is '\u200b' or '\u200c' or '\u200d' or '\ufeff'
                || (c >= '\u202a' && c <= '\u202e') || (c >= '\u2066' && c <= '\u2069'))
                continue;
            builder.Append(c);
            lastWasSpace = false;
        }

        var clean = builder.ToString().TrimEnd();
        if (clean.Length == 0) return null;
        return clean.Length <= maxLength ? clean : clean[..maxLength].TrimEnd();
    }

    public static bool IsValidReportReason(string? reason) =>
        reason != null && ReportReasons.Contains(reason);

    // ¿Puede senderId escribir a recipientUsername? Solo si son amigos aceptados y ninguno ha
    // bloqueado al otro. El motivo exacto no se distingue hacia fuera: quien ha sido bloqueado
    // recibe el mismo error que quien escribe a alguien que no es su amigo.
    public static async Task<(User? Recipient, string? ErrorCode)> CheckCanMessageAsync(
        AppDbContext db, int senderId, string recipientUsername)
    {
        var recipient = await db.Users.FirstOrDefaultAsync(u => u.Username == recipientUsername);
        if (recipient == null || recipient.Id == senderId)
            return (null, ErrorCodes.ChatNotAllowed);

        bool friends = await db.Friendships.AnyAsync(f =>
            f.Status == FriendshipStatus.Accepted &&
            ((f.RequesterId == senderId && f.AddresseeId == recipient.Id) ||
             (f.RequesterId == recipient.Id && f.AddresseeId == senderId)));
        if (!friends) return (null, ErrorCodes.ChatNotAllowed);

        bool blocked = await db.UserBlocks.AnyAsync(b =>
            (b.BlockerId == senderId && b.BlockedId == recipient.Id) ||
            (b.BlockerId == recipient.Id && b.BlockedId == senderId));
        if (blocked) return (null, ErrorCodes.ChatNotAllowed);

        return (recipient, null);
    }
}

// Límite de velocidad del chat por jugador: 10 mensajes cada 10 segundos. En memoria, como las
// salas; si el servidor se reinicia, la cuenta vuelve a empezar.
public class ChatRateLimiter
{
    public const int MaxMessages = 10;
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(10);

    private readonly ConcurrentDictionary<int, Queue<DateTime>> sent = new();

    public bool TryAcquire(int userId) => TryAcquire(userId, DateTime.UtcNow);

    public bool TryAcquire(int userId, DateTime now)
    {
        var queue = sent.GetOrAdd(userId, _ => new Queue<DateTime>());
        lock (queue)
        {
            while (queue.Count > 0 && now - queue.Peek() >= Window)
                queue.Dequeue();
            if (queue.Count >= MaxMessages) return false;
            queue.Enqueue(now);
            return true;
        }
    }
}
