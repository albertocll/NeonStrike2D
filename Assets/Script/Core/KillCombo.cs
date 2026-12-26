// Combo de bajas: matar seguido multiplica los puntos de cada enemigo. Se corta al recibir daño o
// si pasa el tiempo sin otra baja. Sin dependencias de Unity para poder probarlo aparte.
// El tope (x3) tiene que coincidir con MaxCombo de MatchResultRules (backend): por encima, el
// servidor rechaza la partida.
public class KillCombo
{
    public const int MaxMultiplier = 3;
    public const float Window = 3f;
    private const int KillsForX2 = 5;
    private const int KillsForX3 = 12;

    private float timeLeft;

    public int Kills { get; private set; }

    public int Multiplier => Kills >= KillsForX3 ? MaxMultiplier : Kills >= KillsForX2 ? 2 : 1;

    // Cuenta la baja y devuelve el multiplicador que se le aplica (esa baja incluida).
    public int RegisterKill()
    {
        Kills++;
        timeLeft = Window;
        return Multiplier;
    }

    // Devuelve true si el combo se acaba de perder por tiempo.
    public bool Tick(float deltaTime)
    {
        if (Kills == 0) return false;
        timeLeft -= deltaTime;
        if (timeLeft > 0f) return false;
        Break();
        return true;
    }

    public void Break()
    {
        Kills = 0;
        timeLeft = 0f;
    }
}
