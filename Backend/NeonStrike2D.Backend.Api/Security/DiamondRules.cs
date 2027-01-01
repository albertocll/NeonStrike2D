using Microsoft.EntityFrameworkCore;
using NeonStrike2D.Backend.Api.Data;

namespace NeonStrike2D.Backend.Api.Security;

// Diamantes: moneda del juego que se gana jugando (issue #201). El saldo solo lo cambia el servidor.
public static class DiamondRules
{
    public const int PointsPerDiamond = 100;
    public const int MaxPerMatch = 300;
    private const int Retries = 5;

    public static int EarnedFor(int score) => Math.Clamp(score / PointsPerDiamond, 0, MaxPerMatch);

    // Suma o resta diamantes y devuelve el saldo nuevo, o null si no hay suficientes. El saldo es token
    // de concurrencia: si otra petición lo cambia a la vez, se vuelve a leer y se repite.
    public static async Task<int?> ChangeAsync(AppDbContext db, int userId, int amount)
    {
        for (var attempt = 1; ; attempt++)
        {
            var user = await db.Users.FirstAsync(u => u.Id == userId);
            if (user.Diamonds + amount < 0) return null;
            user.Diamonds += amount;
            try
            {
                await db.SaveChangesAsync();
                return user.Diamonds;
            }
            catch (DbUpdateConcurrencyException e) when (attempt < Retries)
            {
                foreach (var entry in e.Entries) await entry.ReloadAsync();
            }
        }
    }
}
