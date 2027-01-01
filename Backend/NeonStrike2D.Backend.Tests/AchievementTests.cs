using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NeonStrike2D.Backend.Api.Data;
using NeonStrike2D.Backend.Api.Models;
using NeonStrike2D.Backend.Api.Security;

namespace NeonStrike2D.Backend.Tests;

// Logros desbloqueables (issue #112): se derivan de los resultados guardados y se guardan una
// sola vez por jugador. Cada prueba usa su propio jugador porque la base es compartida.
public class AchievementTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory factory;

    public AchievementTests(ApiFactory factory) => this.factory = factory;

    private async Task<(HttpClient Client, User User)> PlayerAsync()
    {
        var user = await factory.AddUserAsync("Logros" + Guid.NewGuid().ToString("N")[..8], "contrasena_larga");
        var client = factory.ClientWithIp(ApiFactory.NewIp());
        client.DefaultRequestHeaders.Authorization = new("Bearer", await factory.LoginAsync(user.Email, "contrasena_larga"));
        return (client, user);
    }

    private static async Task<(HttpStatusCode Status, JsonElement Body)> SaveMatchAsync(
        HttpClient client, int bestWave, int score, int enemiesKilled = 0,
        int collectiblesCollected = 0, int durationSeconds = 0, bool isCoop = false)
    {
        var response = await client.PostAsJsonAsync("/match/result", new
        {
            bestWave,
            score,
            enemiesKilled,
            collectiblesCollected,
            durationSeconds,
            isCoop,
        });
        return (response.StatusCode, await response.Content.ReadFromJsonAsync<JsonElement>());
    }

    private static async Task<JsonElement> AchievementsAsync(HttpClient client, string path = "/me/achievements") =>
        await client.GetFromJsonAsync<JsonElement>(path);

    private static JsonElement Achievement(JsonElement body, string id) =>
        body.GetProperty("achievements").EnumerateArray().Single(a => a.GetProperty("id").GetString() == id);

    private static string[] NewlyUnlocked(JsonElement body) =>
        body.GetProperty("newlyUnlocked").EnumerateArray().Select(a => a.GetString()!).ToArray();

    [Fact]
    public async Task SinPartidas_TodosPendientesConSuObjetivo()
    {
        var (client, _) = await PlayerAsync();
        var body = await AchievementsAsync(client);

        Assert.Equal(7, body.GetProperty("achievements").GetArrayLength());
        Assert.Empty(NewlyUnlocked(body));
        foreach (var achievement in AchievementCatalog.All)
        {
            var state = Achievement(body, achievement.Id);
            Assert.False(state.GetProperty("unlocked").GetBoolean());
            Assert.Equal(0, state.GetProperty("progress").GetInt32());
            Assert.Equal(achievement.Target, state.GetProperty("target").GetInt32());
        }
    }

    [Fact]
    public async Task Partida_DesbloqueaYNoSeRepite()
    {
        var (client, _) = await PlayerAsync();

        var (status, saved) = await SaveMatchAsync(client, bestWave: 5, score: 1200,
            enemiesKilled: 12, collectiblesCollected: 4, durationSeconds: 300);
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(new[] { "first-blood", "survivor" }, NewlyUnlocked(saved).OrderBy(id => id));

        var body = await AchievementsAsync(client);
        Assert.Empty(NewlyUnlocked(body));
        Assert.True(Achievement(body, "first-blood").GetProperty("unlocked").GetBoolean());
        Assert.Equal(1, Achievement(body, "first-blood").GetProperty("progress").GetInt32());
        Assert.Equal(5, Achievement(body, "survivor").GetProperty("progress").GetInt32());
        Assert.Equal(5, Achievement(body, "veteran").GetProperty("progress").GetInt32());
        Assert.False(Achievement(body, "veteran").GetProperty("unlocked").GetBoolean());
        Assert.NotEqual(JsonValueKind.Null, Achievement(body, "survivor").GetProperty("unlockedAt").ValueKind);

        // La misma partida otra vez: nada nuevo, el desbloqueo es idempotente.
        var (_, again) = await SaveMatchAsync(client, bestWave: 5, score: 1200,
            enemiesKilled: 12, collectiblesCollected: 4, durationSeconds: 300);
        Assert.Empty(NewlyUnlocked(again));
    }

    [Fact]
    public async Task Totales_SeSumanEntrePartidas()
    {
        var (client, _) = await PlayerAsync();

        await SaveMatchAsync(client, bestWave: 10, score: 6000,
            enemiesKilled: 60, collectiblesCollected: 25, durationSeconds: 600);
        var (_, second) = await SaveMatchAsync(client, bestWave: 10, score: 6000,
            enemiesKilled: 45, collectiblesCollected: 25, durationSeconds: 600);

        Assert.Contains("centurion", NewlyUnlocked(second));
        Assert.Contains("collector", NewlyUnlocked(second));

        var body = await AchievementsAsync(client);
        // El progreso se queda en el objetivo aunque el total lo pase.
        Assert.Equal(100, Achievement(body, "centurion").GetProperty("progress").GetInt32());
        Assert.Equal(50, Achievement(body, "collector").GetProperty("progress").GetInt32());
        Assert.True(Achievement(body, "veteran").GetProperty("unlocked").GetBoolean());
        Assert.True(Achievement(body, "unstoppable").GetProperty("unlocked").GetBoolean());
    }

    [Fact]
    public async Task Cooperativa_DesbloqueaCompaneroSinDiamantesNiRanking()
    {
        var (client, user) = await PlayerAsync();

        var (status, saved) = await SaveMatchAsync(client, bestWave: 3, score: 4000,
            enemiesKilled: 20, durationSeconds: 300, isCoop: true);
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains("companion", NewlyUnlocked(saved));
        Assert.Equal(0, saved.GetProperty("diamondsEarned").GetInt32());

        var ranking = await factory.ClientWithIp(ApiFactory.NewIp())
            .GetFromJsonAsync<JsonElement>("/ranking");
        Assert.DoesNotContain(ranking.EnumerateArray(),
            entry => entry.GetProperty("userId").GetInt32() == user.Id);
    }

    [Theory]
    [InlineData(1, 1000, 0, 60)]    // enemigos imposibles en la oleada 1 ni invocando
    [InlineData(1, 0, 50, 0)]       // coleccionables sin tiempo para que salgan
    [InlineData(5, -1, 0, 60)]      // negativos
    [InlineData(5, 0, 0, 43201)]    // más de 12 h
    public async Task EstadisticasImposibles_SeRechazanSinGuardar(
        int bestWave, int enemiesKilled, int collectiblesCollected, int durationSeconds)
    {
        var (client, _) = await PlayerAsync();

        var (status, body) = await SaveMatchAsync(client, bestWave, score: 100,
            enemiesKilled, collectiblesCollected, durationSeconds);
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("SCORE_REJECTED", body.GetProperty("code").GetString());

        var achievements = await AchievementsAsync(client);
        Assert.DoesNotContain(achievements.GetProperty("achievements").EnumerateArray(),
            a => a.GetProperty("unlocked").GetBoolean());
    }

    [Fact]
    public async Task PartidaLargaConInvocadores_SeAcepta()
    {
        // Caso borde legítimo: pelea de 1 h hasta la oleada 40. Hivemind invoca 5 cada 3,5 s
        // (unos 5140 en esa hora), más los enemigos de las oleadas anteriores y los Herald.
        // Con el tope solo por oleada (2144) se rechazaba la partida entera y se perdían los
        // diamantes y el ranking; el término por duración lo deja pasar sin abrir la mano a
        // cifras imposibles para ese tiempo.
        Assert.True(MatchResultRules.AreStatsValid(40, 6000, 100, 3600));
        Assert.False(MatchResultRules.AreStatsValid(40, 20000, 100, 3600));

        var (client, _) = await PlayerAsync();
        var (status, saved) = await SaveMatchAsync(client, bestWave: 40, score: 20000,
            enemiesKilled: 6000, collectiblesCollected: 100, durationSeconds: 3600);
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains("centurion", NewlyUnlocked(saved));
    }

    [Fact]
    public async Task PartidasAntiguas_CuentanAlPedirLosLogros()
    {
        var (client, user) = await PlayerAsync();

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var session = new GameSession
            {
                RoomId = "antigua_" + user.Id,
                Player1Id = user.Id,
                Player2Id = user.Id,
                Status = "finished",
            };
            db.GameSessions.Add(session);
            await db.SaveChangesAsync();
            db.GameResults.Add(new GameResult
            {
                UserId = user.Id,
                GameSessionId = session.Id,
                RoundsWon = 10,
                Score = 6000,
            });
            await db.SaveChangesAsync();
        }

        var body = await AchievementsAsync(client);
        Assert.Contains("veteran", NewlyUnlocked(body));
        Assert.Contains("unstoppable", NewlyUnlocked(body));
        // Sin enemigos guardados en las partidas antiguas, esos logros siguen pendientes.
        Assert.False(Achievement(body, "first-blood").GetProperty("unlocked").GetBoolean());

        Assert.Empty(NewlyUnlocked(await AchievementsAsync(client)));
    }

    [Fact]
    public async Task SoloLosPropios_NiPidiendoOtroId()
    {
        var (client, user) = await PlayerAsync();
        await SaveMatchAsync(client, bestWave: 10, score: 6000, enemiesKilled: 30, durationSeconds: 600);

        var (other, _) = await PlayerAsync();
        var body = await AchievementsAsync(other, $"/me/achievements?userId={user.Id}");
        Assert.DoesNotContain(body.GetProperty("achievements").EnumerateArray(),
            a => a.GetProperty("unlocked").GetBoolean());
    }

    [Fact]
    public async Task SinSesion_NoHayLogros() =>
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await factory.ClientWithIp(ApiFactory.NewIp()).GetAsync("/me/achievements")).StatusCode);

    [Fact]
    public async Task BorrarLaCuenta_BorraLosLogros()
    {
        var (client, user) = await PlayerAsync();
        await SaveMatchAsync(client, bestWave: 5, score: 100, enemiesKilled: 3, durationSeconds: 120);

        var response = await client.DeleteAsync("/me");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.UserAchievements.AnyAsync(a => a.UserId == user.Id));
    }
}
