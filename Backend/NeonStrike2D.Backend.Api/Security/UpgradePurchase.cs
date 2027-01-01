using Microsoft.EntityFrameworkCore;
using NeonStrike2D.Backend.Api.Data;
using NeonStrike2D.Backend.Api.Models;

namespace NeonStrike2D.Backend.Api.Security;

// Compra de una mejora con diamantes (issue #202). El cobro y la subida de nivel se guardan en la
// misma transacción: o los dos o ninguno, y el saldo nunca queda negativo.
public static class UpgradePurchase
{
    public enum Outcome
    {
        Bought,
        CharacterNotFound,
        StatNotFound,
        Maxed,
        Outdated,
        NotEnoughDiamonds,
    }

    public sealed record Result(Outcome Outcome, int Level, int Diamonds);

    private const int Retries = 5;

    // expectedLevel es el nivel que el jugador veía al pulsar: si el nivel real ya cambió (doble
    // toque, otra sesión a la vez), no se cobra nada y el cliente recarga el catálogo.
    public static async Task<Result> BuyAsync(
        AppDbContext db, int userId, string? character, string? stat, int expectedLevel)
    {
        string? characterId = UpgradeCatalog.FindCharacter(character);
        if (characterId == null) return new Result(Outcome.CharacterNotFound, 0, 0);
        UpgradeStat? upgradeStat = UpgradeCatalog.FindStat(stat);
        if (upgradeStat == null) return new Result(Outcome.StatNotFound, 0, 0);

        for (var attempt = 1; ; attempt++)
        {
            var user = await db.Users.FirstAsync(u => u.Id == userId);
            var row = await db.UserCharacterUpgrades.FirstOrDefaultAsync(
                r => r.UserId == userId && r.Character == characterId && r.Stat == upgradeStat.Id);
            int level = row?.Level ?? 0;

            if (expectedLevel != level)
                return new Result(Outcome.Outdated, level, user.Diamonds);
            if (level >= UpgradeCatalog.MaxLevel)
                return new Result(Outcome.Maxed, level, user.Diamonds);

            int cost = UpgradeCatalog.CostFromLevel(level)!.Value;
            if (user.Diamonds < cost)
                return new Result(Outcome.NotEnoughDiamonds, level, user.Diamonds);

            // Saldo y nivel son tokens de concurrencia: si otra petición toca cualquiera de los
            // dos a la vez, guardar falla y se vuelve a leer todo desde cero.
            user.Diamonds -= cost;
            if (row == null)
            {
                row = new UserCharacterUpgrade
                {
                    UserId = userId,
                    Character = characterId,
                    Stat = upgradeStat.Id,
                    Level = 1,
                };
                db.UserCharacterUpgrades.Add(row);
            }
            else
            {
                row.Level = level + 1;
                row.UpdatedAt = DateTime.UtcNow;
            }

            try
            {
                await db.SaveChangesAsync();
                return new Result(Outcome.Bought, row.Level, user.Diamonds);
            }
            catch (Exception e) when (attempt < Retries &&
                (e is DbUpdateException ||
                 // La base en memoria de las pruebas avisa de la clave duplicada así, no con
                 // DbUpdateException como Postgres.
                 (e is ArgumentException && e.Message.Contains("same key"))))
            {
                // Concurrencia o dos primeras compras a la vez chocando en la clave: se descarta
                // lo intentado (sin cobrar) y se repite con los datos recién leídos.
                db.ChangeTracker.Clear();
            }
        }
    }
}
