using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NeonStrike2D.Backend.Api.Data;
using NeonStrike2D.Backend.Api.Models;
using NeonStrike2D.Backend.Api.Security;

namespace NeonStrike2D.Backend.Tests;

// Mejoras de stats con diamantes (issue #202).
public class CharacterUpgradeTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory factory;

    public CharacterUpgradeTests(ApiFactory factory) => this.factory = factory;

    private async Task<(User User, HttpClient Client)> PlayerAsync(int diamonds)
    {
        var user = await factory.AddUserAsync("Mejora" + Guid.NewGuid().ToString("N")[..8], "contrasena_larga");
        using (var scope = factory.Services.CreateScope())
            await DiamondRules.ChangeAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), user.Id, diamonds);

        return (user, await ClientAsync(user));
    }

    private async Task<HttpClient> ClientAsync(User user)
    {
        var client = factory.ClientWithIp(ApiFactory.NewIp());
        client.DefaultRequestHeaders.Authorization = new("Bearer", await factory.LoginAsync(user.Email, "contrasena_larga"));
        return client;
    }

    private static async Task<(HttpStatusCode Status, JsonElement Body)> BuyAsync(
        HttpClient client, string character, string stat, int expectedLevel)
    {
        var response = await client.PostAsJsonAsync("/shop/upgrades/buy",
            new { character, stat, expectedLevel });
        string text = await response.Content.ReadAsStringAsync();
        try
        {
            return (response.StatusCode, JsonDocument.Parse(text).RootElement);
        }
        catch (JsonException)
        {
            throw new InvalidOperationException($"Respuesta no JSON ({response.StatusCode}): {text}");
        }
    }

    private static async Task<JsonElement> CatalogAsync(HttpClient client) =>
        await client.GetFromJsonAsync<JsonElement>("/shop/upgrades");

    private static JsonElement Entry(JsonElement catalog, string character, string stat) =>
        catalog.GetProperty("upgrades").EnumerateArray().Single(e =>
            e.GetProperty("character").GetString() == character &&
            e.GetProperty("stat").GetString() == stat);

    [Fact]
    public async Task Catalogo_TraeLosCuatroPersonajesYLasTresStats()
    {
        var (_, client) = await PlayerAsync(0);
        var catalog = await CatalogAsync(client);

        Assert.Equal(0, catalog.GetProperty("diamonds").GetInt32());
        Assert.Equal(12, catalog.GetProperty("upgrades").GetArrayLength());
        var health = Entry(catalog, "violet", "health");
        Assert.Equal(0, health.GetProperty("level").GetInt32());
        Assert.Equal(UpgradeCatalog.MaxLevel, health.GetProperty("maxLevel").GetInt32());
        Assert.Equal(4, health.GetProperty("percentPerLevel").GetInt32());
        Assert.Equal(75, health.GetProperty("nextCost").GetInt32());
    }

    [Fact]
    public async Task Comprar_CobraYSeQuedaGuardada()
    {
        var (_, client) = await PlayerAsync(500);
        var (status, body) = await BuyAsync(client, "Violet", "health", 0);
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(1, body.GetProperty("level").GetInt32());
        Assert.Equal(425, body.GetProperty("diamonds").GetInt32());
        Assert.Equal(125, body.GetProperty("nextCost").GetInt32());

        var catalog = await CatalogAsync(client);
        Assert.Equal(425, catalog.GetProperty("diamonds").GetInt32());
        Assert.Equal(1, Entry(catalog, "violet", "health").GetProperty("level").GetInt32());
        // Las demás stats y personajes no se tocan.
        Assert.Equal(0, Entry(catalog, "violet", "speed").GetProperty("level").GetInt32());
        Assert.Equal(0, Entry(catalog, "nyx", "health").GetProperty("level").GetInt32());
    }

    [Fact]
    public async Task SinSaldo_NoMejoraNiCobra()
    {
        var (_, client) = await PlayerAsync(74);
        var (status, body) = await BuyAsync(client, "atlas", "damage", 0);
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("NOT_ENOUGH_DIAMONDS", body.GetProperty("code").GetString());

        var catalog = await CatalogAsync(client);
        Assert.Equal(74, catalog.GetProperty("diamonds").GetInt32());
        Assert.Equal(0, Entry(catalog, "atlas", "damage").GetProperty("level").GetInt32());
    }

    [Fact]
    public async Task PersonajeOStatInventados_NoDanNada()
    {
        var (_, client) = await PlayerAsync(500);
        Assert.Equal("CHARACTER_NOT_FOUND",
            (await BuyAsync(client, "inventado", "health", 0)).Body.GetProperty("code").GetString());
        Assert.Equal("UPGRADE_NOT_FOUND",
            (await BuyAsync(client, "violet", "suerte", 0)).Body.GetProperty("code").GetString());
        Assert.Equal(500, (await CatalogAsync(client)).GetProperty("diamonds").GetInt32());
    }

    [Fact]
    public async Task AlTope_NoSePuedeSeguirComprando()
    {
        var (_, client) = await PlayerAsync(10_000);
        for (int level = 0; level < UpgradeCatalog.MaxLevel; level++)
            Assert.Equal(HttpStatusCode.OK, (await BuyAsync(client, "cyrus", "speed", level)).Status);

        // 75 + 125 + 200 + 300 + 450 = 1.150 por stat al máximo.
        var catalog = await CatalogAsync(client);
        Assert.Equal(10_000 - 1_150, catalog.GetProperty("diamonds").GetInt32());
        var speed = Entry(catalog, "cyrus", "speed");
        Assert.Equal(UpgradeCatalog.MaxLevel, speed.GetProperty("level").GetInt32());
        Assert.Equal(0, speed.GetProperty("nextCost").GetInt32());

        var (status, body) = await BuyAsync(client, "cyrus", "speed", UpgradeCatalog.MaxLevel);
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("UPGRADE_MAXED", body.GetProperty("code").GetString());
        Assert.Equal(10_000 - 1_150, (await CatalogAsync(client)).GetProperty("diamonds").GetInt32());
    }

    [Fact]
    public async Task NivelQueYaNoEs_NoCobra()
    {
        var (_, client) = await PlayerAsync(500);
        await BuyAsync(client, "nyx", "damage", 0);

        // Repetir la misma compra (mismo nivel esperado) no vuelve a cobrar.
        var (status, body) = await BuyAsync(client, "nyx", "damage", 0);
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("UPGRADE_OUTDATED", body.GetProperty("code").GetString());
        Assert.Equal(425, (await CatalogAsync(client)).GetProperty("diamonds").GetInt32());
    }

    [Fact]
    public async Task DobleCompraALaVez_SoloCobraUna()
    {
        var (user, client) = await PlayerAsync(10_000);
        var other = await ClientAsync(user);

        var results = await Task.WhenAll(
            BuyAsync(client, "violet", "damage", 0),
            BuyAsync(other, "violet", "damage", 0));

        Assert.Single(results, r => r.Status == HttpStatusCode.OK);
        var catalog = await CatalogAsync(client);
        Assert.Equal(1, Entry(catalog, "violet", "damage").GetProperty("level").GetInt32());
        Assert.Equal(10_000 - 75, catalog.GetProperty("diamonds").GetInt32());
    }

    [Fact]
    public async Task DobleCompraConSaldoJusto_NoDejaElSaldoNegativo()
    {
        var (user, client) = await PlayerAsync(75);
        var other = await ClientAsync(user);

        var results = await Task.WhenAll(
            BuyAsync(client, "atlas", "health", 0),
            BuyAsync(other, "atlas", "health", 0));

        Assert.Single(results, r => r.Status == HttpStatusCode.OK);
        var catalog = await CatalogAsync(client);
        Assert.Equal(1, Entry(catalog, "atlas", "health").GetProperty("level").GetInt32());
        Assert.Equal(0, catalog.GetProperty("diamonds").GetInt32());
    }

    [Fact]
    public async Task SoloSeMejoraLoPropio()
    {
        var (owner, ownerClient) = await PlayerAsync(500);
        var (_, otherClient) = await PlayerAsync(500);
        await BuyAsync(ownerClient, "violet", "health", 0);

        // El otro jugador no ve la mejora ajena...
        Assert.Equal(0, Entry(await CatalogAsync(otherClient), "violet", "health")
            .GetProperty("level").GetInt32());

        // ...y aunque mande el id del dueño en el cuerpo, se mejora a sí mismo, no al dueño.
        var response = await otherClient.PostAsJsonAsync("/shop/upgrades/buy",
            new { character = "violet", stat = "health", expectedLevel = 0, userId = owner.Id });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, Entry(await CatalogAsync(ownerClient), "violet", "health")
            .GetProperty("level").GetInt32());
        Assert.Equal(425, (await CatalogAsync(ownerClient)).GetProperty("diamonds").GetInt32());
    }

    [Fact]
    public async Task SinSesion_NoHayMejoras() =>
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await factory.ClientWithIp(ApiFactory.NewIp()).GetAsync("/shop/upgrades")).StatusCode);
}
