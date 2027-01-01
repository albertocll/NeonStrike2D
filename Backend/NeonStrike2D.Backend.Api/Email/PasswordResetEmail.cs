using NeonStrike2D.Backend.Api.Security;

namespace NeonStrike2D.Backend.Api.Email;

// Texto del correo de recuperación, en español o en inglés según el idioma del juego.
public static class PasswordResetEmail
{
    public sealed record Mail(string Subject, string Text, string Html);

    public static Mail Build(string code, bool english) => Build(code, english, twoFactor: false);

    // twoFactor: el código es para terminar de iniciar sesión (issue #200), no para cambiar la clave.
    public static Mail Build(string code, bool english, bool twoFactor)
    {
        int minutes = (int)PasswordResetRules.Lifetime.TotalMinutes;

        string subject, intro, expiry, ignore;
        if (english && twoFactor)
        {
            subject = "Your NeonStrike2D login code";
            intro = "Use this code in the game to finish signing in:";
            expiry = $"The code expires in {minutes} minutes and can only be used once.";
            ignore = "If you didn't try to sign in, ignore this email and consider changing your password.";
        }
        else if (english)
        {
            subject = "Your NeonStrike2D password reset code";
            intro = "Use this code in the game to choose a new password:";
            expiry = $"The code expires in {minutes} minutes and can only be used once.";
            ignore = "If you didn't ask for it, ignore this email: your password stays the same.";
        }
        else if (twoFactor)
        {
            subject = "Tu código para iniciar sesión en NeonStrike2D";
            intro = "Escribe este código en el juego para terminar de iniciar sesión:";
            expiry = $"El código caduca en {minutes} minutos y solo sirve una vez.";
            ignore = "Si no has intentado iniciar sesión tú, ignora este correo y valora cambiar tu contraseña.";
        }
        else
        {
            subject = "Tu código para recuperar la contraseña de NeonStrike2D";
            intro = "Escribe este código en el juego para elegir una contraseña nueva:";
            expiry = $"El código caduca en {minutes} minutos y solo sirve una vez.";
            ignore = "Si no lo has pedido tú, ignora este correo: tu contraseña no cambia.";
        }

        string text = $"{intro}\n\n{code}\n\n{expiry}\n\n{ignore}\n\nNeonStrike2D";
        string html =
            "<div style=\"font-family:Arial,Helvetica,sans-serif;font-size:16px;color:#222\">" +
            $"<p>{intro}</p>" +
            $"<p style=\"font-size:32px;font-weight:bold;letter-spacing:6px\">{code}</p>" +
            $"<p>{expiry}</p>" +
            $"<p>{ignore}</p>" +
            "<p>NeonStrike2D</p>" +
            "</div>";

        return new Mail(subject, text, html);
    }
}
