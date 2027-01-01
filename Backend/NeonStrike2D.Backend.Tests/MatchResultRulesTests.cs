using NeonStrike2D.Backend.Api.Security;

namespace NeonStrike2D.Backend.Tests;

public class MatchResultRulesTests
{
    [Fact]
    public void Tope_OleadaUno()
    {
        // 150 * 3 enemigos * combo 3 + 50 de bonus + 2000 por tiempo = 3400, por 2.
        Assert.Equal(6800, MatchResultRules.MaxScoreFor(1));
        Assert.Equal(6800, MatchResultRules.MaxScoreFor(0));
    }

    [Fact]
    public void Tope_OleadaDiez_IncluyeUnJefe()
    {
        // Enemigos 150 * (3+...+12) * combo 3 = 33 750; bonus 50 * 55 = 2750; tiempo 20 000; jefe 3000.
        Assert.Equal(2 * (33750 + 2750 + 20000 + 3000), MatchResultRules.MaxScoreFor(10));
    }

    [Fact]
    public void Tope_CreceConLaOleadaYNoSeDesborda()
    {
        Assert.True(MatchResultRules.MaxScoreFor(60) > MatchResultRules.MaxScoreFor(59));
        Assert.True(MatchResultRules.MaxScoreFor(MatchResultRules.MaxWave) < int.MaxValue);
    }

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(12, 9876, true)]
    [InlineData(1, 6800, true)]
    [InlineData(1, 6801, false)]
    [InlineData(-1, 0, false)]
    [InlineData(5, -1, false)]
    [InlineData(1001, 0, false)]
    public void IsValid(int wave, int score, bool expected)
    {
        Assert.Equal(expected, MatchResultRules.IsValid(wave, score));
    }

    [Fact]
    public void TopeEnemigos_SumaDosPorSegundoDePartida()
    {
        // Oleada 10: (3+...+12 + 1 jefe) * 2 = 152 de base, más 2 enemigos por segundo.
        Assert.Equal(152, MatchResultRules.MaxEnemiesFor(10, 0));
        Assert.Equal(152 + 2 * 3600, MatchResultRules.MaxEnemiesFor(10, 3600));
    }

    [Fact]
    public void IsValid_PeleaLargaContraInvocadores_SeAcepta()
    {
        // Una hora en la oleada 10 contra Hivemind (5 cada 3,5 s, unos 1,43/s) da unos
        // 5.143 invocados más los de la oleada: legítimo aunque pase de largo la base
        // por oleada (152), así que no se pierde la partida por el estadístico.
        Assert.True(MatchResultRules.IsValid(10, 50000, 5200, 3600, 0));
    }

    [Fact]
    public void IsValid_EnemigosImposibles_SeRechaza()
    {
        // Ni con el término de duración: en 60 s el tope de la oleada 10 es 152 + 120 = 272.
        Assert.True(MatchResultRules.IsValid(10, 50000, 272, 60, 0));
        Assert.False(MatchResultRules.IsValid(10, 50000, 273, 60, 0));
        Assert.False(MatchResultRules.IsValid(10, 50000, 100000, 60, 0));
    }
}
