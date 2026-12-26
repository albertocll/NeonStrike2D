using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NeonStrike2D.Backend.Api.Data;
using NeonStrike2D.Backend.Api.Security;

namespace NeonStrike2D.Backend.Tests;

// Tienda de skins con diamantes (issue #115).
public class SkinShopTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory factory;

    public SkinShopTests(ApiFactory factory) => this.factory = factory;

    private async Task<HttpClient> PlayerAsync(int diamonds)
    {
        var user = await factory.AddUserAsync("Skin" + Guid.NewGuid().ToString("N")[..8], "contrasena_larga");
        using (var scope = factory.Services.CreateScope())
            await DiamondRules.ChangeAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), user.Id, diamonds);

        var client = factory.ClientWithIp(ApiFactory.NewIp());
        client.DefaultRequestHeaders.Authorization = new("Bearer", await factory.LoginAsync(user.Email, "contrasena_larga"));
        return client;
    }

    private static async Task<(HttpStatusCode Status, JsonElement Body)> UnlockAsync(HttpClient client, string skinId)
    {
        var response = await client.PostAsJsonAsync("/shop/skins/unlock", new { skinId });
        return (response.StatusCode, await response.Content.ReadFromJsonAsync<JsonElement>());
    }

    [Fact]
    public async Task Desbloquear_CobraYSeQuedaGuardada()
    {
        var client = await PlayerAsync(500);
        var (status, body) = await UnlockAsync(client, "nyx-1");
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(350, body.GetProperty("diamonds").GetInt32());

        var shop = await client.GetFromJsonAsync<JsonElement>("/shop/skins");
        Assert.Equal(350, shop.GetProperty("diamonds").GetInt32());
        var owned = shop.GetProperty("skins").EnumerateArray().Where(s => s.GetProperty("owned").GetBoolean()).ToList();
        Assert.Equal("nyx-1", Assert.Single(owned).GetProperty("id").GetString());
    }

    [Fact]
    public async Task Repetida_NoVuelveACobrar()
    {
        var client = await PlayerAsync(500);
        await UnlockAsync(client, "atlas-1");
        Assert.Equal("SKIN_ALREADY_OWNED", (await UnlockAsync(client, "atlas-1")).Body.GetProperty("code").GetString());
        Assert.Equal(350, (await client.GetFromJsonAsync<JsonElement>("/me/diamonds")).GetProperty("diamonds").GetInt32());
    }

    [Fact]
    public async Task SinSaldoOInventada_NoDaNada()
    {
        var client = await PlayerAsync(149);
        Assert.Equal("NOT_ENOUGH_DIAMONDS", (await UnlockAsync(client, "violet-1")).Body.GetProperty("code").GetString());
        Assert.Equal("SKIN_NOT_FOUND", (await UnlockAsync(client, "gratis")).Body.GetProperty("code").GetString());

        var shop = await client.GetFromJsonAsync<JsonElement>("/shop/skins");
        Assert.Equal(149, shop.GetProperty("diamonds").GetInt32());
        Assert.DoesNotContain(shop.GetProperty("skins").EnumerateArray(), s => s.GetProperty("owned").GetBoolean());
    }

    [Fact]
    public async Task SinSesion_NoHayTienda() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.ClientWithIp(ApiFactory.NewIp()).GetAsync("/shop/skins")).StatusCode);
}
