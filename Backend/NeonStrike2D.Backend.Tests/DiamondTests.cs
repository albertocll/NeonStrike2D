using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NeonStrike2D.Backend.Api.Data;
using NeonStrike2D.Backend.Api.Security;

namespace NeonStrike2D.Backend.Tests;

// Diamantes por partida y saldo (issue #201).
public class DiamondTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory factory;

    public DiamondTests(ApiFactory factory) => this.factory = factory;

    [Theory]
    [InlineData(0, 0)]
    [InlineData(99, 0)]
    [InlineData(1250, 12)]
    [InlineData(1_000_000, DiamondRules.MaxPerMatch)]
    public void Formula(int score, int expected) => Assert.Equal(expected, DiamondRules.EarnedFor(score));

    [Fact]
    public async Task CadaPartida_SumaAlSaldo()
    {
        var client = factory.ClientWithIp(ApiFactory.NewIp());
        client.DefaultRequestHeaders.Authorization = new("Bearer", await factory.NewUserTokenAsync("Diam" + Guid.NewGuid().ToString("N")[..8]));

        Assert.Equal(12, await PlayAsync(client, 1250));
        Assert.Equal(17, await PlayAsync(client, 599));
        var balance = await client.GetFromJsonAsync<JsonElement>("/me/diamonds");
        Assert.Equal(17, balance.GetProperty("diamonds").GetInt32());

        // Un resultado rechazado no da diamantes.
        var fake = await client.PostAsJsonAsync("/match/result", new { bestWave = 1, score = 900_000_000 });
        Assert.Equal(HttpStatusCode.BadRequest, fake.StatusCode);
        balance = await client.GetFromJsonAsync<JsonElement>("/me/diamonds");
        Assert.Equal(17, balance.GetProperty("diamonds").GetInt32());
    }

    [Fact]
    public async Task Gastar_NuncaDejaElSaldoNegativo()
    {
        var user = await factory.AddUserAsync("Gasta" + Guid.NewGuid().ToString("N")[..8], "contrasena_larga");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(10, await DiamondRules.ChangeAsync(db, user.Id, 10));
        Assert.Null(await DiamondRules.ChangeAsync(db, user.Id, -11));
        Assert.Equal(0, await DiamondRules.ChangeAsync(db, user.Id, -10));
    }

    private static async Task<int> PlayAsync(HttpClient client, int score)
    {
        var response = await client.PostAsJsonAsync("/match/result", new { bestWave = 3, score });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("diamonds").GetInt32();
    }
}
