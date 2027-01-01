namespace NeonStrike2D.Backend.Api.Dtos;

public class BuyUpgradeRequest
{
    public string Character { get; set; } = string.Empty;
    public string Stat { get; set; } = string.Empty;

    // Nivel que el jugador veía al pulsar comprar. Si el nivel real ya no es ese (doble toque,
    // otra sesión), el servidor no cobra: así una misma compra no se paga dos veces.
    public int ExpectedLevel { get; set; }
}
