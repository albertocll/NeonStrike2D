using Microsoft.EntityFrameworkCore;
using NeonStrike2D.Backend.Api.Data;
using NeonStrike2D.Backend.Api.Models;

namespace NeonStrike2D.Backend.Api.Security;

// Estado de un logro para un jugador: progreso (con tope en el objetivo) y si está desbloqueado.
public sealed record AchievementState(string Id, int Progress, int Target, bool Unlocked, DateTime? UnlockedAt);

// Desbloqueo de logros (issue #112): se evalúa desde los GameResult guardados, así que también
// cuentan las partidas antiguas (oleada y puntos; enemigos y coleccionables desde que se guardan).
// Desbloquear es idempotente: la clave (UserId, AchievementId) impide filas repetidas y una
// segunda evaluación no devuelve el logro como nuevo.
public static class AchievementRules
{
    public static async Task<(IReadOnlyList<AchievementState> States, IReadOnlyList<string> NewlyUnlocked)>
        EvaluateAsync(AppDbContext db, int userId)
    {
        var totals = await db.GameResults
            .Where(r => r.UserId == userId)
            .GroupBy(r => 1)
            .Select(g => new
            {
                BestWave = g.Max(r => r.RoundsWon),
                BestScore = g.Max(r => r.Score),
                EnemiesKilled = g.Sum(r => (long)r.EnemiesKilled),
                CollectiblesCollected = g.Sum(r => (long)r.CollectiblesCollected),
                CoopMatches = g.Count(r => r.IsCoop),
            })
            .FirstOrDefaultAsync();

        long ProgressOf(Achievement achievement) => achievement.Metric switch
        {
            AchievementMetric.EnemiesKilled => totals?.EnemiesKilled ?? 0,
            AchievementMetric.BestWave => totals?.BestWave ?? 0,
            AchievementMetric.CollectiblesCollected => totals?.CollectiblesCollected ?? 0,
            AchievementMetric.CoopMatches => totals?.CoopMatches ?? 0,
            AchievementMetric.BestScore => totals?.BestScore ?? 0,
            _ => 0,
        };

        var unlocked = await db.UserAchievements
            .Where(a => a.UserId == userId)
            .ToDictionaryAsync(a => a.AchievementId, a => a.UnlockedAt);

        var newly = new List<string>();
        foreach (var achievement in AchievementCatalog.All)
        {
            if (unlocked.ContainsKey(achievement.Id)) continue;
            if (ProgressOf(achievement) < achievement.Target) continue;

            var row = new UserAchievement { UserId = userId, AchievementId = achievement.Id };
            db.UserAchievements.Add(row);
            newly.Add(achievement.Id);
            unlocked[achievement.Id] = row.UnlockedAt;
        }

        if (newly.Count > 0)
        {
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Otra petición simultánea desbloqueó lo mismo primero: no es nuevo para esta.
                foreach (var entry in db.ChangeTracker.Entries<UserAchievement>()
                             .Where(e => e.State == EntityState.Added).ToList())
                    entry.State = EntityState.Detached;
                newly.Clear();

                unlocked = await db.UserAchievements
                    .Where(a => a.UserId == userId)
                    .ToDictionaryAsync(a => a.AchievementId, a => a.UnlockedAt);
            }
        }

        var states = AchievementCatalog.All.Select(achievement => new AchievementState(
            achievement.Id,
            (int)Math.Min(ProgressOf(achievement), achievement.Target),
            achievement.Target,
            unlocked.ContainsKey(achievement.Id),
            unlocked.TryGetValue(achievement.Id, out var at) ? at : null)).ToList();

        return (states, newly);
    }
}
