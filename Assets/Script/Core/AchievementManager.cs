using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

// Dibujo del icono de cada logro, generado por código (AchievementIcon) con la paleta del juego.
public enum AchievementIconKind
{
    Drop,
    Waves,
    Crown,
    Crosshair,
    Gem,
    Duo,
    Bolt,
}

public class AchievementDefinition
{
    public string Id { get; }
    public int Target { get; }
    public AchievementIconKind Icon { get; }
    public Color Color { get; }

    public AchievementDefinition(string id, int target, AchievementIconKind icon, Color color)
    {
        Id = id;
        Target = target;
        Icon = icon;
        Color = color;
    }

    // Nombre y descripción en LocalizedTexts (Roboto: llevan mayúsculas, ñ, tildes y cifras).
    public string NameKey => $"achievement.{Id}.name";
    public string DescriptionKey => $"achievement.{Id}.desc";
}

// Logros (issue #112). El servidor manda: calcula el progreso desde las partidas guardadas y
// guarda qué está desbloqueado. Aquí solo se guarda lo último recibido para pintar el panel y
// se avisa con un toast de lo que una partida acaba de desbloquear.
public static class AchievementManager
{
    private static readonly Color Cyan = new Color(0f, 0.898f, 1f, 1f);
    private static readonly Color Magenta = new Color(1f, 0.25f, 0.85f, 1f);
    private static readonly Color Violet = new Color(0.62f, 0.35f, 1f, 1f);
    private static readonly Color Amber = new Color(1f, 0.72f, 0.2f, 1f);
    private static readonly Color Mint = new Color(0.25f, 1f, 0.65f, 1f);

    // Mismos ids y objetivos que AchievementCatalog en el servidor.
    public static readonly IReadOnlyList<AchievementDefinition> All = new[]
    {
        new AchievementDefinition("first-blood", 1, AchievementIconKind.Drop, Magenta),
        new AchievementDefinition("survivor", 5, AchievementIconKind.Waves, Cyan),
        new AchievementDefinition("veteran", 10, AchievementIconKind.Crown, Amber),
        new AchievementDefinition("centurion", 100, AchievementIconKind.Crosshair, Magenta),
        new AchievementDefinition("collector", 50, AchievementIconKind.Gem, Mint),
        new AchievementDefinition("companion", 1, AchievementIconKind.Duo, Violet),
        new AchievementDefinition("unstoppable", 5000, AchievementIconKind.Bolt, Amber),
    };

    private static readonly Dictionary<string, AchievementStateDto> States = new Dictionary<string, AchievementStateDto>();

    // Cuenta dueña de lo guardado en States (0 = ninguna). Al cambiar de sesión se descarta:
    // sin esto, la segunda cuenta veía los logros de la primera mientras cargaban los suyos
    // (o para siempre si la carga fallaba).
    private static int ownerUserId;

    public static event Action Changed;
    public static bool IsLoaded { get; private set; }

    public static AchievementDefinition Find(string id)
    {
        foreach (var definition in All)
            if (definition.Id == id) return definition;
        return null;
    }

    public static AchievementStateDto StateFor(string id) =>
        id != null && States.TryGetValue(id, out var state) ? state : null;

    public static bool IsUnlocked(string id) => StateFor(id)?.unlocked == true;

    // Progreso con tope en el objetivo: "3 / 5". Las cifras van en Roboto en la interfaz.
    public static string FormatProgress(int progress, int target) =>
        $"{Mathf.Clamp(progress, 0, target)} / {target}";

    public static string ProgressText(AchievementDefinition definition)
    {
        var state = StateFor(definition.Id);
        return FormatProgress(state?.progress ?? 0, definition.Target);
    }

    // Trae el estado del servidor. false si no hay sesión o falla la red.
    public static async Task<bool> LoadAsync()
    {
        if (ApiManager.Instance == null || NetworkManager.Instance == null) return false;
        int userId = NetworkManager.Instance.UserId;
        if (userId <= 0) return false;

        var response = await ApiManager.Instance.GetAchievementsAsync();
        if (response == null) return false;
        // Si la sesión cambió mientras cargaba, la respuesta es de la cuenta anterior.
        if (NetworkManager.Instance == null || NetworkManager.Instance.UserId != userId) return false;

        Use(response, userId);
        return true;
    }

    public static void Use(AchievementsResponse response, int userId)
    {
        States.Clear();
        ownerUserId = userId;
        foreach (var state in response?.achievements ?? Array.Empty<AchievementStateDto>())
            if (state != null && !string.IsNullOrEmpty(state.id)) States[state.id] = state;
        IsLoaded = true;
        Changed?.Invoke();
    }

    // Lo llama NetworkManager en cada cambio de sesión (entrar, invitado, cerrar sesión,
    // borrar la cuenta). La misma cuenta conserva la caché (p. ej. al cambiar el nombre).
    public static void OnSessionChanged(int userId)
    {
        if (ownerUserId != userId) Clear();
    }

    public static void Clear()
    {
        if (States.Count == 0 && !IsLoaded && ownerUserId == 0) return;
        States.Clear();
        ownerUserId = 0;
        IsLoaded = false;
        Changed?.Invoke();
    }

    // Lo que la partida que acaba de guardarse ha desbloqueado: toast por logro, en orden.
    public static void OnNewlyUnlocked(string[] achievementIds)
    {
        if (achievementIds == null) return;

        // El desbloqueo es de la sesión actual: si la caché era de otra cuenta, fuera.
        int userId = NetworkManager.Instance != null ? NetworkManager.Instance.UserId : ownerUserId;
        if (userId != ownerUserId)
        {
            States.Clear();
            IsLoaded = false;
            ownerUserId = userId;
        }

        foreach (string id in achievementIds)
        {
            var definition = Find(id);
            if (definition == null) continue;

            if (!States.TryGetValue(id, out var state))
                States[id] = state = new AchievementStateDto { id = id, target = definition.Target };
            state.unlocked = true;
            state.progress = definition.Target;

            AchievementToast.Show(definition);
        }
        Changed?.Invoke();
    }

    // Sin recarga de dominio al entrar en Play, el estado sobreviviría entre sesiones.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        States.Clear();
        ownerUserId = 0;
        IsLoaded = false;
        Changed = null;
    }
}
