using System.Collections.Generic;

// Tabla única de textos del juego: clave -> (español, inglés).
// Textos en Orbitronio: en minúscula, sin signos de puntuación y sin ñ ni tildes.
// Textos en Roboto o LiberationSans: escritura normal, con mayúsculas, signos y ñ.
// Los nombres de niveles, personajes y jefes no se traducen y no están aquí.
public static class LocalizedTexts
{
    private static readonly Dictionary<string, (string es, string en)> Texts = new()
    {
        // Menú principal (Orbitronio)
        { "menu.play", ("jugar", "play") },
        { "menu.login", ("iniciar sesion", "login") },
        { "menu.signup", ("registrarse", "sign up") },
        { "menu.guest", ("jugar como invitado", "play as guest") },
        { "menu.options", ("opciones", "options") },
        { "menu.about", ("acerca de", "about") },
        { "menu.exit", ("salir", "exit") },
        { "common.close", ("cerrar", "close") },
        { "common.back", ("volver", "back") },
        { "register.title", ("registro", "sign up") },

        // Recuperar contraseña (Orbitronio)
        { "forgot.title", ("recuperar clave", "reset password") },
        { "forgot.send", ("pedir codigo", "get code") },
        { "reset.title", ("nueva clave", "new password") },
        { "reset.confirm", ("cambiar", "change") },

        // Opciones (Orbitronio)
        { "options.music", ("musica", "music") },
        { "options.sfx", ("efectos", "effects") },
        { "options.leftHanded", ("modo zurdo", "left handed") },
        { "options.logout", ("cerrar sesion", "log out") },
        { "options.deleteAccount", ("borrar cuenta", "delete account") },
        { "options.privacy", ("politica de privacidad", "privacy policy") },
        { "options.terms", ("terminos de uso", "terms of use") },

        // Diálogo de borrar cuenta (Orbitronio)
        { "delete.title", ("borrar cuenta", "delete account") },
        { "delete.body", ("tu cuenta y tus datos se borraran para siempre", "your account and data will be deleted forever") },
        { "delete.cancel", ("cancelar", "cancel") },
        { "delete.confirm", ("borrar", "delete") },
        { "delete.working", ("borrando", "deleting") },
        { "delete.error", ("no se pudo borrar la cuenta revisa tu conexion", "could not delete the account check your connection") },

        // Salir del juego (Orbitronio)
        { "exit.title", ("salir del juego", "exit game") },
        { "exit.yes", ("si", "yes") },
        { "exit.no", ("no", "no") },

        // Login y registro: etiquetas y enlaces en Orbitronio (sin eñes, tildes ni signos); lo que se escribe, en Roboto
        { "login.userLabel", ("correo o usuario", "email or username") },
        { "login.passwordLabel", ("clave", "password") },
        { "login.noAccount", ("no tienes cuenta", "no account") },
        { "login.remember", ("recordar cuenta", "remember me") },
        { "register.usernameLabel", ("usuario", "username") },
        { "register.emailLabel", ("correo", "email") },
        { "register.haveAccount", ("ya tienes cuenta", "have an account") },
        { "placeholder.userOrEmail", ("correo o usuario", "email or username") },
        { "placeholder.password", ("clave", "password") },
        { "placeholder.username", ("usuario", "username") },
        { "placeholder.email", ("correo", "email") },
        { "placeholder.friendName", ("nombre de usuario", "username") },

        // Recuperar contraseña: igual, etiquetas en Orbitronio y placeholder en Roboto
        { "login.forgotPassword", ("he olvidado la clave", "forgot password") },
        { "reset.codeLabel", ("codigo", "code") },
        { "reset.newPasswordLabel", ("clave nueva", "new password") },
        { "reset.repeatLabel", ("repite la clave", "repeat password") },
        { "reset.noCode", ("no te ha llegado", "no code yet") },
        { "placeholder.code", ("código de 6 cifras", "6 digit code") },
        { "placeholder.newPassword", ("clave nueva", "new password") },
        { "placeholder.repeatPassword", ("repite la clave", "repeat password") },

        // Ventana de escritura (botones en Orbitronio, nombre del campo en la fuente del campo)
        { "entry.accept", ("aceptar", "accept") },
        { "entry.cancel", ("cancelar", "cancel") },
        { "entry.friendName", ("Nombre de usuario", "Username") },

        // Entrar con Google (issue #75): título y botón en Orbitronio, mensajes en Roboto
        { "username.title", ("elige tu nombre", "choose your name") },
        { "username.confirm", ("aceptar", "accept") },
        { "username.saving", ("Guardando...", "Saving...") },
        { "google.unavailable", ("El inicio de sesión con Google no está disponible.", "Google sign-in is not available.") },
        { "google.error", ("No se pudo iniciar sesión con Google.", "Could not sign in with Google.") },
        { "google.cancelled", ("Inicio de sesión cancelado.", "Sign-in cancelled.") },
        { "google.otherAccount", ("Ese correo ya está vinculado a otra cuenta de Google.", "That email is already linked to another Google account.") },
        { "google.useGoogle", ("Esta cuenta entra con el botón de Google.", "This account signs in with the Google button.") },

        // Mensajes de login y registro (Roboto)
        { "msg.fillFields", ("Rellena todos los campos.", "Fill in all fields.") },
        { "msg.connecting", ("Conectando...", "Connecting...") },
        { "msg.welcome", ("¡Bienvenido, {0}!", "Welcome, {0}!") },
        { "msg.connectError", ("No se pudo conectar con el servidor.", "Could not connect to the server.") },
        { "msg.usernameRule", ("El nombre de usuario debe tener entre 3 y 16 caracteres: letras, números o _.", "Username must be 3 to 16 characters: letters, numbers or _.") },
        { "msg.registering", ("Registrando...", "Signing up...") },
        { "msg.registered", ("Registro correcto. Ahora inicia sesión.", "Account created. Now log in.") },
        { "msg.registerError", ("No se pudo completar el registro.", "Sign up failed.") },

        // Mensajes de recuperar contraseña (Roboto)
        { "forgot.hint", ("Escribe tu correo y te enviaremos un código.", "Enter your email and we'll send you a code.") },
        { "forgot.sending", ("Enviando...", "Sending...") },
        { "forgot.error", ("No se pudo pedir el código.", "Could not request the code.") },
        { "reset.sent", ("Si el correo está registrado, te llegará un código. Caduca en 15 minutos.", "If the email is registered, you'll get a code. It expires in 15 minutes.") },
        { "reset.codeRule", ("El código tiene 6 cifras.", "The code has 6 digits.") },
        { "reset.mismatch", ("Las contraseñas no coinciden.", "Passwords don't match.") },
        { "reset.changing", ("Cambiando...", "Changing...") },
        { "reset.error", ("No se pudo cambiar la contraseña.", "Could not change the password.") },
        { "reset.done", ("Contraseña cambiada. Ya puedes iniciar sesión.", "Password changed. You can log in now.") },

        // Mensajes del servidor, traducidos en el cliente (Roboto)
        { "server.usernameRequired", ("El nombre de usuario es obligatorio.", "Username is required.") },
        { "server.emailRequired", ("El correo es obligatorio.", "Email is required.") },
        { "server.passwordRequired", ("La contraseña es obligatoria.", "Password is required.") },
        { "server.emailTaken", ("Ese correo ya está registrado.", "That email is already registered.") },
        { "server.usernameTaken", ("Ese nombre de usuario ya está en uso.", "That username is already taken.") },
        { "server.registered", ("Usuario registrado correctamente.", "Account created.") },
        { "server.loginRequired", ("El correo o usuario es obligatorio.", "Email or username is required.") },
        { "server.badCredentials", ("Credenciales incorrectas.", "Wrong email, username or password.") },
        { "server.loginOk", ("Sesión iniciada.", "Logged in.") },
        { "server.playerOffline", ("El jugador no está conectado.", "That player is not online.") },
        { "server.invalidEmail", ("El correo no es válido.", "That email is not valid.") },
        { "server.passwordRule", ("La contraseña debe tener entre 8 y 128 caracteres.", "Password must be 8 to 128 characters.") },
        { "server.rateLimited", ("Demasiados intentos. Espera un poco y vuelve a probar.", "Too many attempts. Wait a moment and try again.") },
        { "server.scoreRejected", ("Resultado de partida no válido.", "Invalid match result.") },
        { "server.userNotFound", ("Usuario no encontrado.", "User not found.") },
        { "server.cannotAddSelf", ("No puedes añadirte a ti mismo.", "You can't add yourself.") },
        { "server.requestExists", ("Ya existe una solicitud entre estos usuarios.", "There is already a request between you.") },
        { "server.requestNotFound", ("Solicitud no encontrada.", "Request not found.") },
        { "server.codeRequired", ("El código es obligatorio.", "The code is required.") },
        { "server.invalidCode", ("El código no es correcto.", "That code is not correct.") },
        { "server.codeExpired", ("El código ha caducado. Pide otro.", "The code has expired. Ask for a new one.") },
        { "server.codeUsed", ("Ese código ya se ha usado. Pide otro.", "That code has already been used. Ask for a new one.") },
        { "server.tooManyAttempts", ("Demasiados intentos con este código. Pide otro.", "Too many attempts with this code. Ask for a new one.") },

        // Selección de personaje (Orbitronio)
        { "select.title", ("elige personaje", "choose character") },
        { "select.diamonds", ("diamantes {0}", "diamonds {0}") },
        { "select.confirm", ("elegir", "select") },
        { "full.buy", ("desbloquear {0}", "unlock {0}") },
        { "full.note", ("Un solo pago desbloquea a Cyrus, Nyx y Atlas", "One payment unlocks Cyrus, Nyx and Atlas") },
        { "full.connecting", ("abriendo tienda", "opening store") },
        { "full.buying", ("comprando", "purchasing") },
        { "full.pending", ("pago pendiente", "payment pending") },
        { "full.retry", ("reintentar tienda", "retry store") },
        { "full.androidOnly", ("disponible en android", "available on android") },
        { "role.balanced", ("dron ia equilibrado", "balanced ai drone") },
        { "role.stealth", ("dron ia sigiloso", "stealth ai drone") },
        { "role.assault", ("dron ia de asalto", "assault ai drone") },
        { "role.armored", ("dron ia blindado", "armored ai drone") },

        // Tienda de skins (issue #115, Orbitronio)
        { "shop.title", ("tienda de skins", "skin shop") },
        { "shop.buy", ("comprar {0}", "buy {0}") },
        { "shop.equip", ("equipar", "equip") },
        { "shop.locked", ("bloqueada", "locked") },
        { "shop.remove", ("quitar", "remove") },
        { "shop.confirm", ("confirmar", "confirm") },
        { "shop.needLogin", ("inicia sesion para ver la tienda", "log in to open the shop") },
        { "shop.open", ("tienda", "shop") },
        { "shop.loading", ("cargando tienda", "loading shop") },
        { "shop.offline", ("tienda no disponible", "shop offline") },
        { "shop.error", ("no se ha podido comprar", "purchase failed") },
        { "shop.notEnough", ("te faltan diamantes", "not enough diamonds") },
        { "shop.alreadyOwned", ("ya la tienes", "you already have it") },
        { "shop.notFound", ("esa skin no existe", "skin not found") },
        { "skin.violet-1", ("violet jade", "violet jade") },
        { "skin.violet-2", ("violet solar", "violet solar") },
        { "skin.cyrus-1", ("cyrus cobalto", "cyrus cobalt") },
        { "skin.cyrus-2", ("cyrus glaciar", "cyrus glacier") },
        { "skin.atlas-1", ("atlas magma", "atlas magma") },
        { "skin.atlas-2", ("atlas imperial", "atlas imperial") },
        { "skin.nyx-1", ("nyx carmesi", "nyx crimson") },
        { "skin.nyx-2", ("nyx fantasma", "nyx phantom") },
        { "stat.attack", ("ataque", "attack") },
        { "stat.defense", ("defensa", "defense") },
        { "stat.fireRate", ("cadencia", "fire rate") },
        { "stat.speed", ("velocidad", "speed") },

        // Amigos e invitaciones (Orbitronio)
        { "friends.title", ("amigos", "friends") },
        { "friends.invite", ("invitar", "invite") },
        { "friends.add", ("agregar", "add") },
        { "friends.decline", ("rechazar", "decline") },
        { "friends.accept", ("aceptar", "accept") },
        { "friends.invites", ("invitaciones", "invites") },
        { "friends.request", ("solicitud de amistad", "friend request") },
        { "friends.challenge", ("desafiar", "challenge") },

        // Amigos e invitaciones (Roboto)
        { "friends.none", ("Tus amigos están en el nexo... o quizás no existen.", "Your friends are in the nexus... or maybe they don't exist.") },
        { "mp.sendingInvite", ("Enviando invitación...", "Sending invite...") },
        { "mp.sendingRequest", ("Enviando solicitud...", "Sending request...") },
        { "mp.requestError", ("No se pudo enviar la solicitud.", "Could not send the request.") },
        { "mp.requestSent", ("¡Solicitud enviada!", "Request sent!") },
        { "mp.friendRequest", ("{0} quiere ser tu amigo", "{0} wants to be your friend") },
        { "mp.waiting", ("Esperando respuesta...", "Waiting for a reply...") },
        { "mp.declined", ("Invitación rechazada.", "Invite declined.") },
        { "mp.invited", ("{0} te ha invitado a jugar", "{0} invited you to play") },

        // Chat entre amigos (issues #67 y #209): botones y título en Orbitronio
        { "chat.title", ("chat", "chat") },
        { "chat.open", ("chat", "chat") },
        { "chat.send", ("enviar", "send") },
        { "chat.report", ("reportar", "report") },
        { "chat.block", ("bloquear", "block") },
        { "chat.unblock", ("desbloquear", "unblock") },
        { "chat.confirm", ("confirmar", "confirm") },
        { "chat.cancel", ("cancelar", "cancel") },
        { "chat.policy", ("normas del chat", "chat rules") },
        { "chat.reason.harassment", ("acoso", "harassment") },
        { "chat.reason.spam", ("spam", "spam") },
        { "chat.reason.other", ("otro", "other") },

        // Chat entre amigos (Roboto): mensajes, campo y avisos
        { "chat.placeholder", ("Escribe un mensaje...", "Write a message...") },
        { "chat.empty", ("Todavía no hay mensajes. Di hola.", "No messages yet. Say hello.") },
        { "chat.you", ("Tú", "You") },
        { "chat.blocked", ("Has bloqueado a este jugador. No podéis escribiros.", "You blocked this player. You cannot message each other.") },
        { "chat.blockDone", ("Jugador bloqueado. Ya no puede escribirte.", "Player blocked. They can no longer message you.") },
        { "chat.unblockDone", ("Jugador desbloqueado.", "Player unblocked.") },
        { "chat.reportHint", ("Elige un motivo. No se avisará al jugador.", "Pick a reason. The player will not be notified.") },
        { "chat.reportSent", ("Reporte enviado. Lo revisaremos.", "Report sent. We will review it.") },
        { "chat.error", ("No se pudo completar la acción. Revisa tu conexión.", "Could not complete the action. Check your connection.") },
        { "server.chatNotAllowed", ("No puedes escribir a este jugador.", "You cannot message this player.") },
        { "server.chatTooLong", ("El mensaje es demasiado largo (máximo 300 caracteres).", "That message is too long (300 characters max).") },
        { "server.chatRateLimited", ("Vas demasiado rápido. Espera unos segundos.", "You are sending too fast. Wait a few seconds.") },
        { "server.chatLoginRequired", ("Inicia sesión para usar el chat.", "Log in to use chat.") },
        { "server.reportReasonInvalid", ("Elige un motivo válido.", "Pick a valid reason.") },

        // Pantalla de carga (Orbitronio)
        { "loading.title", ("cargando", "loading") },
        { "loading.heart", ("corazon cura 20 de vida", "heart heals 20 hp") },
        { "loading.chip", ("chip suma 100 puntos", "chip gives 100 points") },
        { "loading.crystal", ("cristal suma 150 puntos", "crystal gives 150 points") },
        { "loading.shield", ("escudo da invulnerabilidad 5 seg", "shield makes you invincible 5 sec") },
        { "loading.heavy", ("arma pesada mayor cadencia 8 seg", "heavy weapon faster fire 8 sec") },
        { "loading.triple", ("disparo triple lanza 3 balas 8 seg", "triple shot fires 3 bullets 8 sec") },
        { "loading.speed", ("velocidad corres mas rapido 8 seg", "speed boost move faster 8 sec") },
        { "loading.dash", ("dash con espacio en pc o click en pantalla", "dash with space on pc or tap the screen") },

        // HUD (Roboto)
        { "hud.hp", ("Vida {0}", "HP {0}") },
        { "hud.score", ("Puntos {0}", "Score {0}") },
        { "hud.wave", ("Oleada {0}", "Wave {0}") },
        { "hud.combo", ("combo x{0}", "combo x{0}") },

        // Pausa (Orbitronio)
        { "pause.title", ("pausa", "pause") },
        { "pause.resume", ("reanudar", "resume") },
        { "pause.restart", ("reiniciar", "restart") },
        { "pause.home", ("inicio", "menu") },
        { "pause.mute", ("silenciar", "mute") },

        // Fin de la partida (Roboto)
        { "gameOver.title", ("Fin de la partida", "Game over") },
        { "gameOver.restart", ("Reiniciar", "Restart") },
        { "gameOver.home", ("Inicio", "Menu") },
        { "gameOver.scores", ("Puntuaciones", "Scores") },
        { "gameOver.wave", ("oleada alcanzada {0}", "wave reached {0}") },
        { "gameOver.score", ("puntos {0}", "score {0}") },
        { "gameOver.newBest", ("nuevo record", "new best") },
        { "gameOver.missing", ("te faltan {0} puntos para tu record", "{0} points to beat your best") },
        { "gameOver.diamonds", ("diamantes ganados {0}   total {1}", "diamonds earned {0}   total {1}") },

        // Ranking
        { "ranking.title", ("ranking", "ranking") },
        { "ranking.loading", ("Cargando...", "Loading...") },
        { "ranking.noSession", ("Ranking no disponible sin sesión iniciada.", "Log in to see the ranking.") },
        { "ranking.noResponse", ("No se pudo conectar con el servidor.", "Could not connect to the server.") },
        { "ranking.error", ("No se pudo cargar el ranking.", "Could not load the ranking.") },
        { "ranking.wave", ("oleada {0}", "wave {0}") },
    };

    // Mensajes que el backend devuelve en español y que el cliente enseña al jugador.
    private static readonly Dictionary<string, string> ServerMessages = new()
    {
        { "El username es obligatorio.", "server.usernameRequired" },
        { "El email es obligatorio.", "server.emailRequired" },
        { "La contraseña es obligatoria.", "server.passwordRequired" },
        { "El nombre de usuario debe tener entre 3 y 16 caracteres: letras, números o _.", "msg.usernameRule" },
        { "Ese email ya está registrado.", "server.emailTaken" },
        { "Ese username ya está en uso.", "server.usernameTaken" },
        { "Usuario registrado correctamente.", "server.registered" },
        { "El email o usuario es obligatorio.", "server.loginRequired" },
        { "Credenciales incorrectas.", "server.badCredentials" },
        { "Login correcto.", "server.loginOk" },
        { "El jugador no está conectado.", "server.playerOffline" },
    };

    // Códigos de error del backend (campo code) y su texto.
    private static readonly Dictionary<string, string> ServerCodes = new()
    {
        { "USERNAME_REQUIRED", "server.usernameRequired" },
        { "EMAIL_REQUIRED", "server.emailRequired" },
        { "PASSWORD_REQUIRED", "server.passwordRequired" },
        { "LOGIN_REQUIRED", "server.loginRequired" },
        { "INVALID_USERNAME", "msg.usernameRule" },
        { "INVALID_EMAIL", "server.invalidEmail" },
        { "INVALID_PASSWORD", "server.passwordRule" },
        { "EMAIL_TAKEN", "server.emailTaken" },
        { "USERNAME_TAKEN", "server.usernameTaken" },
        { "BAD_CREDENTIALS", "server.badCredentials" },
        { "RATE_LIMITED", "server.rateLimited" },
        { "SCORE_REJECTED", "server.scoreRejected" },
        { "USER_NOT_FOUND", "server.userNotFound" },
        { "CANNOT_ADD_SELF", "server.cannotAddSelf" },
        { "REQUEST_EXISTS", "server.requestExists" },
        { "REQUEST_NOT_FOUND", "server.requestNotFound" },
        { "PLAYER_OFFLINE", "server.playerOffline" },
        { "CODE_REQUIRED", "server.codeRequired" },
        { "INVALID_CODE", "server.invalidCode" },
        { "CODE_EXPIRED", "server.codeExpired" },
        { "CODE_USED", "server.codeUsed" },
        { "TOO_MANY_ATTEMPTS", "server.tooManyAttempts" },
        { "GOOGLE_UNAVAILABLE", "google.unavailable" },
        { "GOOGLE_INVALID_TOKEN", "google.error" },
        { "GOOGLE_EMAIL_NOT_VERIFIED", "google.error" },
        { "GOOGLE_OTHER_ACCOUNT", "google.otherAccount" },
        { "USE_GOOGLE", "google.useGoogle" },
        { "CHAT_NOT_ALLOWED", "server.chatNotAllowed" },
        { "CHAT_TOO_LONG", "server.chatTooLong" },
        { "CHAT_RATE_LIMITED", "server.chatRateLimited" },
        { "CHAT_LOGIN_REQUIRED", "server.chatLoginRequired" },
        { "REPORT_REASON_INVALID", "server.reportReasonInvalid" },
        { "SKIN_NOT_FOUND", "shop.notFound" },
        { "SKIN_ALREADY_OWNED", "shop.alreadyOwned" },
        { "NOT_ENOUGH_DIAMONDS", "shop.notEnough" },
    };

    public static IEnumerable<string> Keys => Texts.Keys;
    public static IEnumerable<string> CodeKeys => ServerCodes.Values;

    public static bool TryGetCodeKey(string code, out string key)
    {
        return ServerCodes.TryGetValue(code, out key);
    }

    public static bool TryGet(string key, LanguageManager.Language language, out string text)
    {
        if (key != null && Texts.TryGetValue(key, out var pair))
        {
            text = language == LanguageManager.Language.Spanish ? pair.es : pair.en;
            return true;
        }
        text = null;
        return false;
    }

    public static bool TryGetServerKey(string message, out string key)
    {
        return ServerMessages.TryGetValue(message, out key);
    }
}
