using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace NeonStrike2D.Backend.Tests;

// Estadísticas acumuladas del jugador (issue #111): GET /me/stats suma las partidas del token.
public class PlayerStatsTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory factory;

    public PlayerStatsTests(ApiFactory factory) => this.factory = factory;

    private async Task<HttpClient> PlayerAsync()
    {
        var user = await factory.AddUserAsync("Stats" + Guid.NewGuid().ToString("N")[..8], "contrasena_larga");
        var client = factory.ClientWithIp(ApiFactory.NewIp());
        client.DefaultRequestHeaders.Authorization = new("Bearer", await factory.LoginAsync(user.Email, "contrasena_larga"));
        return client;
    }

    private static Task<HttpResponseMessage> PostResultAsync(HttpClient client, int bestWave, int score,
        int enemiesKilled, int durationSeconds, int collectiblesCollected) =>
        client.PostAsJsonAsync("/match/result", new { bestWave, score, enemiesKilled, durationSeconds, collectiblesCollected });

    private static async Task<JsonElement> StatsAsync(HttpClient client, string url = "/me/stats") =>
        await client.GetFromJsonAsync<JsonElement>(url);

    private static void AssertStats(JsonElement stats, int games, int enemies, int bestWave, int bestScore,
        int playTimeSeconds, int collectibles)
    {
        Assert.Equal(games, stats.GetProperty("gamesPlayed").GetInt32());
        Assert.Equal(enemies, stats.GetProperty("enemiesKilled").GetInt32());
        Assert.Equal(bestWave, stats.GetProperty("bestWave").GetInt32());
        Assert.Equal(bestScore, stats.GetProperty("bestScore").GetInt32());
        Assert.Equal(playTimeSeconds, stats.GetProperty("playTimeSeconds").GetInt32());
        Assert.Equal(collectibles, stats.GetProperty("collectiblesCollected").GetInt32());
    }

    [Fact]
    public async Task SinPartidas_TodoACero()
    {
        var client = await PlayerAsync();
        AssertStats(await StatsAsync(client), 0, 0, 0, 0, 0, 0);
    }

    [Fact]
    public async Task AcumulaEntrePartidas()
    {
        var client = await PlayerAsync();

        var first = await PostResultAsync(client, bestWave: 3, score: 500, enemiesKilled: 10,
            durationSeconds: 300, collectiblesCollected: 20);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var second = await PostResultAsync(client, bestWave: 5, score: 900, enemiesKilled: 15,
            durationSeconds: 420, collectiblesCollected: 30);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        // Partidas, enemigos, tiempo y coleccionables se suman; oleada y puntos se quedan con el mejor.
        AssertStats(await StatsAsync(client), games: 2, enemies: 25, bestWave: 5, bestScore: 900,
            playTimeSeconds: 720, collectibles: 50);
    }

    [Fact]
    public async Task NoVeLasEstadisticasDeOtro()
    {
        var owner = await PlayerAsync();
        var other = await PlayerAsync();

        var posted = await PostResultAsync(owner, bestWave: 4, score: 700, enemiesKilled: 12,
            durationSeconds: 240, collectiblesCollected: 10);
        Assert.Equal(HttpStatusCode.OK, posted.StatusCode);

        // El otro jugador solo ve las suyas (ninguna), pida lo que pida en la dirección.
        AssertStats(await StatsAsync(other), 0, 0, 0, 0, 0, 0);
        AssertStats(await StatsAsync(other, "/me/stats?userId=1"), 0, 0, 0, 0, 0, 0);
        AssertStats(await StatsAsync(owner), 1, 12, 4, 700, 240, 10);
    }

    [Fact]
    public async Task SinSesion_401()
    {
        var response = await factory.ClientWithIp(ApiFactory.NewIp()).GetAsync("/me/stats");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(99999, 300, 0)]   // más enemigos de los que salen hasta la oleada 3
    [InlineData(-1, 300, 0)]      // enemigos negativos
    [InlineData(0, -1, 0)]        // duración negativa
    [InlineData(0, 999999, 0)]    // partida de más de 12 horas
    [InlineData(0, 60, 9999)]     // coleccionables imposibles en un minuto
    [InlineData(0, 300, -1)]      // coleccionables negativos
    public async Task EnvioInvalido_400YNoSuma(int enemiesKilled, int durationSeconds, int collectiblesCollected)
    {
        var client = await PlayerAsync();

        var response = await PostResultAsync(client, bestWave: 3, score: 500,
            enemiesKilled, durationSeconds, collectiblesCollected);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("SCORE_REJECTED", body.GetProperty("code").GetString());
        AssertStats(await StatsAsync(client), 0, 0, 0, 0, 0, 0);
    }
}
