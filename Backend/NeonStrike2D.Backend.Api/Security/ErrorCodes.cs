namespace NeonStrike2D.Backend.Api.Security;

// Códigos de error que acompañan al mensaje en las respuestas: el cliente 1.0.1 los traduce
// y la 1.0.0 sigue enseñando el mensaje.
public static class ErrorCodes
{
    public const string UsernameRequired = "USERNAME_REQUIRED";
    public const string EmailRequired = "EMAIL_REQUIRED";
    public const string PasswordRequired = "PASSWORD_REQUIRED";
    public const string LoginRequired = "LOGIN_REQUIRED";
    public const string InvalidUsername = "INVALID_USERNAME";
    public const string InvalidEmail = "INVALID_EMAIL";
    public const string InvalidPassword = "INVALID_PASSWORD";
    public const string EmailTaken = "EMAIL_TAKEN";
    public const string UsernameTaken = "USERNAME_TAKEN";
    public const string BadCredentials = "BAD_CREDENTIALS";
    public const string RateLimited = "RATE_LIMITED";
    public const string ScoreRejected = "SCORE_REJECTED";
    public const string UserNotFound = "USER_NOT_FOUND";
    public const string CannotAddSelf = "CANNOT_ADD_SELF";
    public const string RequestExists = "REQUEST_EXISTS";
    public const string RequestNotFound = "REQUEST_NOT_FOUND";
    public const string PlayerOffline = "PLAYER_OFFLINE";

    // Recuperación de contraseña (issue #199).
    public const string CodeRequired = "CODE_REQUIRED";
    public const string InvalidCode = "INVALID_CODE";
    public const string CodeExpired = "CODE_EXPIRED";
    public const string CodeUsed = "CODE_USED";
    public const string TooManyAttempts = "TOO_MANY_ATTEMPTS";

    // Inicio de sesión con Google (issue #75).
    public const string GoogleUnavailable = "GOOGLE_UNAVAILABLE";
    public const string GoogleInvalidToken = "GOOGLE_INVALID_TOKEN";
    public const string GoogleEmailNotVerified = "GOOGLE_EMAIL_NOT_VERIFIED";
    public const string GoogleOtherAccount = "GOOGLE_OTHER_ACCOUNT";
    public const string UseGoogle = "USE_GOOGLE";

    // Chat entre amigos y moderación (issues #67 y #209). CHAT_NOT_ALLOWED no distingue entre
    // no ser amigos y estar bloqueado, para no avisar a quien ha sido bloqueado.
    public const string ChatNotAllowed = "CHAT_NOT_ALLOWED";
    public const string ChatTooLong = "CHAT_TOO_LONG";
    public const string ChatRateLimited = "CHAT_RATE_LIMITED";
    public const string ChatLoginRequired = "CHAT_LOGIN_REQUIRED";
    public const string ReportReasonInvalid = "REPORT_REASON_INVALID";

    // Tienda de skins (issue #115).
    public const string SkinNotFound = "SKIN_NOT_FOUND";
    public const string SkinAlreadyOwned = "SKIN_ALREADY_OWNED";
    public const string NotEnoughDiamonds = "NOT_ENOUGH_DIAMONDS";
}
