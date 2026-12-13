public static class GameData
{
    public static string SelectedCharacter { get; set; } = "Violet";
    public static string RoomId { get; set; } = "";
    public static string RemoteCharacter { get; set; } = "";
    public static string Username { get; set; } = "";
    public static string RemoteUsername { get; set; } = "";
    public static bool IsHost { get; set; } = false;

    public static bool IsCoop => !string.IsNullOrEmpty(RoomId) && NetworkManager.Instance != null && NetworkManager.Instance.IsConnected;

    public static void ClearCoopSession()
    {
        RoomId = "";
        RemoteCharacter = "";
        RemoteUsername = "";
        IsHost = false;
    }
}