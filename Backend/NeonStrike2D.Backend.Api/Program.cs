using System.Text;
using System.Security.Claims;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

using NeonStrike2D.Backend.Api.Data;
using NeonStrike2D.Backend.Api.Dtos;
using NeonStrike2D.Backend.Api.Email;
using NeonStrike2D.Backend.Api.Hubs;
using NeonStrike2D.Backend.Api.Models;
using NeonStrike2D.Backend.Api.Security;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var jwtKey = builder.Configuration["Jwt:Key"];
var jwtIssuer = builder.Configuration["Jwt:Issuer"];
var jwtAudience = builder.Configuration["Jwt:Audience"];

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey!))
        };

        // Cuenta borrada o contraseña cambiada después de emitir el token: 401 (issues #280 y #326).
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                if (await SessionTokens.CurrentUsernameAsync(context.Principal!, db) == null)
                    context.Fail("Sesión cerrada.");
            }
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddGameRateLimits();
builder.Services.AddSingleton<PasswordResetLimiter>();
builder.Services.AddSingleton<IGoogleTokenVerifier, GoogleTokenVerifier>();
builder.Services.AddHostedService<PasswordResetCleanup>();

// Correo de recuperación de contraseña con Brevo (issue #199).
builder.Services.AddHttpClient(BrevoPasswordResetMailer.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(15));
builder.Services.AddSingleton<IPasswordResetMailer, BrevoPasswordResetMailer>();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNameCaseInsensitive = true;
});

var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    // Las pruebas usan una base de datos en memoria, sin migraciones.
    if (db.Database.IsRelational())
        db.Database.Migrate();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseWebSockets();

// ── GENERAL ──────────────────────────────────────────────────────────────────

app.MapGet("/", () => "NeonStrike2D Backend API running").RequireRateLimiting(RateLimits.Public);

app.MapGet("/me", async (ClaimsPrincipal user, AppDbContext db) =>
{
    var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    var username = user.FindFirst(ClaimTypes.Name)?.Value;
    var email = user.FindFirst(ClaimTypes.Email)?.Value;

    // Un token de una cuenta ya borrada no restaura la sesión (issue #280).
    if (!int.TryParse(userId, out var id)) return Results.Unauthorized();
    var twoFactor = await db.Users.Where(u => u.Id == id).Select(u => (bool?)u.TwoFactorEnabled).FirstOrDefaultAsync();
    if (twoFactor == null) return Results.Unauthorized();

    return Results.Ok(new { UserId = userId, Username = username, Email = email, TwoFactorEnabled = twoFactor.Value });
}).RequireAuthorization().RequireRateLimiting(RateLimits.Session);

// Borrado de cuenta (issue #280, requisito de Google Play): borra el usuario y todos sus datos
// en una transacción y cierra su WebSocket si está conectado.
app.MapDelete("/me", async (ClaimsPrincipal user, AppDbContext db) =>
{
    var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)!.Value);
    var username = await db.Users.Where(u => u.Id == userId).Select(u => u.Username).FirstOrDefaultAsync();
    if (username == null) return Results.NotFound();

    await using (var tx = await db.Database.BeginTransactionAsync())
    {
        var sessions = db.GameSessions.Where(s => s.Player1Id == userId || s.Player2Id == userId || s.WinnerId == userId);
        await db.GameResults.Where(r => r.UserId == userId || sessions.Any(s => s.Id == r.GameSessionId)).ExecuteDeleteAsync();
        await sessions.ExecuteDeleteAsync();
        await db.Friendships.Where(f => f.RequesterId == userId || f.AddresseeId == userId).ExecuteDeleteAsync();
        await db.PasswordResetCodes.Where(c => c.UserId == userId).ExecuteDeleteAsync();
        await db.Users.Where(u => u.Id == userId).ExecuteDeleteAsync();
        await tx.CommitAsync();
    }

    await WebSocketHandler.DisconnectUserAsync(username);
    return Results.Ok(new { Success = true });
}).RequireAuthorization().RequireRateLimiting(RateLimits.Session);

// ── AUTH ─────────────────────────────────────────────────────────────────────

app.MapPost("/register", async (RegisterRequest request, AppDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(request.Username))
        return Results.BadRequest(new RegisterResponse { Success = false, Message = "El username es obligatorio.", Code = ErrorCodes.UsernameRequired });

    if (string.IsNullOrWhiteSpace(request.Email))
        return Results.BadRequest(new RegisterResponse { Success = false, Message = "El email es obligatorio.", Code = ErrorCodes.EmailRequired });

    if (string.IsNullOrWhiteSpace(request.Password))
        return Results.BadRequest(new RegisterResponse { Success = false, Message = "La contraseña es obligatoria.", Code = ErrorCodes.PasswordRequired });

    var username = request.Username.Trim();
    var email = request.Email.Trim();

    if (!AccountRules.IsValidUsername(username))
        return Results.BadRequest(new RegisterResponse { Success = false, Message = "El nombre de usuario debe tener entre 3 y 16 caracteres: letras, números o _.", Code = ErrorCodes.InvalidUsername });

    if (!AccountRules.IsValidEmail(email))
        return Results.BadRequest(new RegisterResponse { Success = false, Message = "El correo no es válido.", Code = ErrorCodes.InvalidEmail });

    // Solo al registrarse: las cuentas antiguas con contraseñas más cortas siguen entrando.
    if (!AccountRules.IsValidPassword(request.Password))
        return Results.BadRequest(new RegisterResponse { Success = false, Message = "La contraseña debe tener entre 8 y 128 caracteres.", Code = ErrorCodes.InvalidPassword });

    if (await db.Users.AnyAsync(u => u.Email.ToLower() == email.ToLower()))
        return Results.BadRequest(new RegisterResponse { Success = false, Message = "Ese email ya está registrado.", Code = ErrorCodes.EmailTaken });

    if (await db.Users.AnyAsync(u => u.Username.ToLower() == username.ToLower()))
        return Results.BadRequest(new RegisterResponse { Success = false, Message = "Ese username ya está en uso.", Code = ErrorCodes.UsernameTaken });

    var user = new User { Username = username, Email = email };
    var passwordHasher = new PasswordHasher<User>();
    user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

    db.Users.Add(user);
    await db.SaveChangesAsync();

    return Results.Ok(new RegisterResponse { Success = true, Message = "Usuario registrado correctamente." });
}).RequireRateLimiting(RateLimits.Register);


// Reto 2FA (issue #200), compartido por el login con contraseña y el de Google: una cuenta
// mixta (Google + contraseña puesta por recuperación) con el 2FA activado no entra por
// /auth/google con JWT directo, pasa por el mismo código por correo. El JWT solo sale de
// /auth/login/verify-2fa.
//
// Emisión limitada por correo (3 por hora, como la recuperación): nadie con la contraseña o
// el Google de la víctima puede inundarle el buzón ni invalidarle el código una y otra vez.
// Además, un código recién enviado (menos de un minuto) no se sustituye: se devuelve el mismo
// estado intermedio y sigue valiendo el que ya va camino del buzón. Si se agota el límite de
// emisión pero queda un código vigente, se conserva ese en vez de dejar al jugador sin salida;
// solo sin código vigente se responde 429.
async Task<IResult> TwoFactorChallengeAsync(User user, string? language, AppDbContext db,
    PasswordResetLimiter limiter, IPasswordResetMailer mailer, ILogger logger)
{
    LoginResponse Intermediate() => new()
    {
        Success = false,
        Message = "Te hemos enviado un código a tu correo para terminar de iniciar sesión.",
        Code = ErrorCodes.TwoFactorRequired,
        UserId = user.Id,
        Username = user.Username,
        Email = user.Email,
        Token = string.Empty,
        RequiresTwoFactor = true,
        TwoFactorEnabled = true
    };

    var email = PasswordResetRules.NormalizeEmail(user.Email);
    var emailHash = PasswordResetRules.HashEmail(email);
    var now = DateTime.UtcNow;
    var current = await db.PasswordResetCodes
        .Where(c => c.EmailHash == emailHash && c.Purpose == PasswordResetRules.PurposeTwoFactorLogin)
        .OrderByDescending(c => c.CreatedAt)
        .FirstOrDefaultAsync();
    bool currentUsable = current != null && current.UserId == user.Id && current.UsedAt == null
        && current.ExpiresAt > now && current.Attempts < PasswordResetRules.MaxAttempts;

    if (currentUsable && current!.CreatedAt > now.AddMinutes(-1))
        return Results.Ok(Intermediate());

    if (!limiter.TryTwoFactorIssue(email))
        return currentUsable
            ? Results.Ok(Intermediate())
            : Results.Json(new LoginResponse { Success = false, Message = RateLimits.RejectedMessage, Code = ErrorCodes.RateLimited },
                statusCode: StatusCodes.Status429TooManyRequests);

    var oldRows = await db.PasswordResetCodes
        .Where(c => (c.EmailHash == emailHash && c.Purpose == PasswordResetRules.PurposeTwoFactorLogin)
                    || c.ExpiresAt < now - PasswordResetRules.KeepExpired)
        .ToListAsync();
    db.PasswordResetCodes.RemoveRange(oldRows);

    var code = PasswordResetRules.NewCode();
    db.PasswordResetCodes.Add(new PasswordResetCode
    {
        EmailHash = emailHash,
        UserId = user.Id,
        Purpose = PasswordResetRules.PurposeTwoFactorLogin,
        CodeHash = PasswordResetRules.HashCode(code),
        CreatedAt = now,
        ExpiresAt = now + PasswordResetRules.Lifetime
    });
    await db.SaveChangesAsync();

    bool english = string.Equals(language?.Trim(), "en", StringComparison.OrdinalIgnoreCase);
    var to = user.Email;
    _ = Task.Run(async () =>
    {
        try
        {
            await mailer.SendTwoFactorCodeAsync(to, code, english);
        }
        catch (Exception e)
        {
            logger.LogError("No se pudo enviar el correo con el código 2FA: {Error}", e.GetType().Name);
        }
    });

    return Results.Ok(Intermediate());
}

app.MapPost("/login", async (LoginRequest request, AppDbContext db, PasswordResetLimiter limiter, IPasswordResetMailer mailer, ILogger<Program> logger) =>
{
    if (string.IsNullOrWhiteSpace(request.Email))
        return Results.BadRequest(new LoginResponse { Success = false, Message = "El email o usuario es obligatorio.", Code = ErrorCodes.LoginRequired });

    if (string.IsNullOrWhiteSpace(request.Password))
        return Results.BadRequest(new LoginResponse { Success = false, Message = "La contraseña es obligatoria.", Code = ErrorCodes.PasswordRequired });

    var input = request.Email.Trim().ToLower();
    User? user;
    if (input.Contains('@'))
        user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == input);
    else
        user = await db.Users.FirstOrDefaultAsync(u => u.Username.ToLower() == input);

    if (user == null)
        return Results.BadRequest(new LoginResponse { Success = false, Message = "Credenciales incorrectas.", Code = ErrorCodes.BadCredentials });

    // Cuenta de Google sin contraseña. Puede ponerse una con el código de recuperación.
    if (string.IsNullOrEmpty(user.PasswordHash))
        return Results.BadRequest(new LoginResponse { Success = false, Message = "Esta cuenta entra con Google.", Code = ErrorCodes.UseGoogle });

    var passwordHasher = new PasswordHasher<User>();
    var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
    if (result == PasswordVerificationResult.Failed)
        return Results.BadRequest(new LoginResponse { Success = false, Message = "Credenciales incorrectas.", Code = ErrorCodes.BadCredentials });

    // 2FA activado (issue #200): contraseña correcta no basta, falta el código por correo.
    if (user.TwoFactorEnabled)
        return await TwoFactorChallengeAsync(user, request.Language, db, limiter, mailer, logger);

    return Results.Ok(LoggedIn(user, "Login correcto."));
}).RequireRateLimiting(RateLimits.Login);

// Verificación 2FA (issue #200): correo + código del login -> JWT. Mismas reglas que la
// recuperación (6 dígitos, 15 minutos, 5 intentos, un solo uso) pero solo valen códigos con
// propósito de login, y solo si la cuenta tiene el 2FA activado.
//
// Sin limitador propio por correo: este endpoint no pide contraseña, así que cualquiera que
// supiera el correo podría quemarlo y dejar al jugador sin poder verificar (y el 429 delataría
// que la cuenta tiene 2FA). No hace falta: cada código admite 5 intentos y solo se emiten 3 por
// hora y correo, así que adivinar queda en 15 intentos por hora y cuenta como máximo. El límite
// por IP del login sigue aplicando.
async Task<IResult> VerifyTwoFactor(VerifyTwoFactorRequest request, AppDbContext db)
{
    static IResult Error(string message, string code) =>
        Results.BadRequest(new LoginResponse { Success = false, Message = message, Code = code });

    if (string.IsNullOrWhiteSpace(request.Email))
        return Error("El email o usuario es obligatorio.", ErrorCodes.LoginRequired);

    if (string.IsNullOrWhiteSpace(request.Code))
        return Error("El código es obligatorio.", ErrorCodes.CodeRequired);

    var input = request.Email.Trim().ToLower();
    var user = input.Contains('@')
        ? await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == input)
        : await db.Users.FirstOrDefaultAsync(u => u.Username.ToLower() == input);

    // Sin cuenta o sin 2FA no hay código que valga; mismo error que un código incorrecto.
    var invalid = Error("El código no es correcto.", ErrorCodes.InvalidCode);
    if (user == null || !user.TwoFactorEnabled)
        return invalid;

    var emailHash = PasswordResetRules.HashEmail(PasswordResetRules.NormalizeEmail(user.Email));
    var entry = await db.PasswordResetCodes
        .Where(c => c.EmailHash == emailHash && c.Purpose == PasswordResetRules.PurposeTwoFactorLogin)
        .OrderByDescending(c => c.CreatedAt)
        .FirstOrDefaultAsync();

    if (entry == null || entry.UserId != user.Id)
        return invalid;

    if (entry.UsedAt != null)
        return Error("Ese código ya se ha usado. Inicia sesión otra vez para recibir otro.", ErrorCodes.CodeUsed);

    if (entry.ExpiresAt <= DateTime.UtcNow)
        return Error("El código ha caducado. Inicia sesión otra vez para recibir otro.", ErrorCodes.CodeExpired);

    var tooMany = Error("Demasiados intentos con este código. Inicia sesión otra vez para recibir otro.", ErrorCodes.TooManyAttempts);
    if (entry.Attempts >= PasswordResetRules.MaxAttempts)
        return tooMany;

    var code = request.Code.Trim();
    if (!PasswordResetRules.IsWellFormed(code) || !PasswordResetRules.VerifyCode(entry.CodeHash, code))
    {
        entry.Attempts++;
        await db.SaveChangesAsync();
        return entry.Attempts >= PasswordResetRules.MaxAttempts ? tooMany : invalid;
    }

    entry.UsedAt = DateTime.UtcNow;
    await db.SaveChangesAsync();
    return Results.Ok(LoggedIn(user, "Login correcto."));
}

app.MapPost("/auth/login/verify-2fa", VerifyTwoFactor).RequireRateLimiting(RateLimits.Login);
app.MapPost("/login/verify-2fa", VerifyTwoFactor).RequireRateLimiting(RateLimits.Login);

// Activar/desactivar el 2FA desde ajustes (issue #200), confirmando la contraseña en los dos
// casos, con límite propio estricto (5 por hora y usuario) para que un token robado no sirva
// para adivinar la contraseña a base de intentos. Al cambiarlo se borran los códigos de login
// pendientes y se revocan las sesiones abiertas (SessionVersion): un JWT anterior, de hasta 30
// días, no puede seguir entrando sin pasar el 2FA recién activado, y tampoco sobrevive a
// desactivarlo. El cliente que hace el cambio recibe un token nuevo en la respuesta y sigue
// dentro; los demás dispositivos tienen que volver a iniciar sesión.
app.MapPut("/me/two-factor", async (SetTwoFactorRequest request, ClaimsPrincipal principal, AppDbContext db) =>
{
    var userId = int.Parse(principal.FindFirst(ClaimTypes.NameIdentifier)!.Value);
    var user = await db.Users.FirstAsync(u => u.Id == userId);

    if (string.IsNullOrEmpty(user.PasswordHash))
        return Results.BadRequest(new { Success = false, Message = "Esta cuenta entra con Google y no tiene contraseña: el 2FA por correo no se puede activar.", Code = ErrorCodes.TwoFactorNoPassword });

    if (string.IsNullOrEmpty(request.Password) ||
        new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
        return Results.BadRequest(new { Success = false, Message = "Credenciales incorrectas.", Code = ErrorCodes.BadCredentials });

    bool changed = user.TwoFactorEnabled != request.Enabled;
    user.TwoFactorEnabled = request.Enabled;
    if (changed) user.SessionVersion++;
    var pending = await db.PasswordResetCodes
        .Where(c => c.UserId == userId && c.Purpose == PasswordResetRules.PurposeTwoFactorLogin)
        .ToListAsync();
    db.PasswordResetCodes.RemoveRange(pending);
    await db.SaveChangesAsync();
    if (changed) await WebSocketHandler.DisconnectUserAsync(user.Username);

    return Results.Ok(LoggedIn(user,
        user.TwoFactorEnabled ? "Verificación en dos pasos activada." : "Verificación en dos pasos desactivada."));
}).RequireAuthorization().RequireRateLimiting(RateLimits.TwoFactorSettings);

// Inicio de sesión con Google (issue #75). El cliente solo manda el id_token; el correo y el
// identificador salen del token una vez verificado en el servidor.
app.MapPost("/auth/google", async (GoogleLoginRequest request, AppDbContext db, IGoogleTokenVerifier google,
    PasswordResetLimiter limiter, IPasswordResetMailer mailer, ILogger<Program> logger) =>
{
    static IResult Error(string message, string code) =>
        Results.BadRequest(new LoginResponse { Success = false, Message = message, Code = code });

    if (!google.IsConfigured)
        return Results.Json(new LoginResponse { Success = false, Message = "El inicio de sesión con Google no está disponible.", Code = ErrorCodes.GoogleUnavailable },
            statusCode: StatusCodes.Status503ServiceUnavailable);

    var identity = string.IsNullOrWhiteSpace(request.IdToken) ? null : await google.VerifyAsync(request.IdToken);
    if (identity == null)
        return Error("El token de Google no es válido.", ErrorCodes.GoogleInvalidToken);

    if (string.IsNullOrWhiteSpace(identity.Email) || !identity.EmailVerified)
        return Error("La cuenta de Google no tiene un correo verificado.", ErrorCodes.GoogleEmailNotVerified);

    var user = await db.Users.FirstOrDefaultAsync(u => u.GoogleSubject == identity.Subject);
    if (user != null)
    {
        // Cuenta mixta con 2FA (issue #200): Google no se salta el código por correo.
        if (user.TwoFactorEnabled)
            return await TwoFactorChallengeAsync(user, request.Language, db, limiter, mailer, logger);
        return Results.Ok(LoggedIn(user, "Login correcto."));
    }

    var email = identity.Email.Trim();
    user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email.ToLower());
    var isNew = user == null;
    if (user == null)
    {
        var baseName = AccountRules.BaseUsername(identity.Name ?? email.Split('@')[0]);
        var username = baseName;
        for (var i = 1; await db.Users.AnyAsync(u => u.Username.ToLower() == username.ToLower()); i++)
            username = baseName + i;

        user = new User { Username = username, Email = email, GoogleSubject = identity.Subject };
        db.Users.Add(user);
    }
    else
    {
        if (user.GoogleSubject != null)
            return Error("Ese correo ya está vinculado a otra cuenta de Google.", ErrorCodes.GoogleOtherAccount);

        // El registro no comprueba el correo: esa contraseña la pudo poner otra persona. Google sí
        // demuestra que el correo es suyo, así que al vincular se quita la contraseña y se cierran
        // las sesiones abiertas. Puede poner otra con el código de recuperación.
        user.GoogleSubject = identity.Subject;
        user.PasswordHash = null;
        user.TwoFactorEnabled = false;
        user.SessionVersion++;
        var pendingTwoFactor = await db.PasswordResetCodes
            .Where(c => c.UserId == user.Id && c.Purpose == PasswordResetRules.PurposeTwoFactorLogin)
            .ToListAsync();
        db.PasswordResetCodes.RemoveRange(pendingTwoFactor);
    }
    await db.SaveChangesAsync();
    if (!isNew) await WebSocketHandler.DisconnectUserAsync(user.Username);

    var response = LoggedIn(user, "Login correcto.");
    response.IsNewAccount = isNew;
    return Results.Ok(response);
}).RequireRateLimiting(RateLimits.Login);

// Cambio de nombre, sobre todo para las cuentas de Google, que nacen con un nombre propuesto (issue #75).
// Devuelve un token nuevo porque el nombre va dentro.
app.MapPut("/me/username", async (ChangeUsernameRequest request, ClaimsPrincipal principal, AppDbContext db) =>
{
    var userId = int.Parse(principal.FindFirst(ClaimTypes.NameIdentifier)!.Value);
    var user = await db.Users.FirstAsync(u => u.Id == userId);

    var username = (request.Username ?? string.Empty).Trim();
    if (!AccountRules.IsValidUsername(username))
        return Results.BadRequest(new LoginResponse { Success = false, Message = "El nombre de usuario debe tener entre 3 y 16 caracteres: letras, números o _.", Code = ErrorCodes.InvalidUsername });

    if (await db.Users.AnyAsync(u => u.Id != userId && u.Username.ToLower() == username.ToLower()))
        return Results.BadRequest(new LoginResponse { Success = false, Message = "Ese username ya está en uso.", Code = ErrorCodes.UsernameTaken });

    var oldUsername = user.Username;
    user.Username = username;
    await db.SaveChangesAsync();

    // El WebSocket está registrado con el nombre viejo: se cierra y el cliente vuelve a conectar.
    if (oldUsername != username)
        await WebSocketHandler.DisconnectUserAsync(oldUsername);

    return Results.Ok(LoggedIn(user, "Nombre de usuario cambiado."));
}).RequireAuthorization().RequireRateLimiting(RateLimits.Session);

// ── RECUPERAR CONTRASEÑA (issue #199) ───────────────────────────────────────

// Pide un código. Responde siempre lo mismo, exista o no el correo. Si existe, guarda el hash de un
// código de 6 dígitos (15 minutos, 5 intentos) y lo envía por correo; si no, guarda el hash de un
// código que nunca se envía, para que /password/reset tampoco delate qué correos tienen cuenta.
// Cada código nuevo borra el anterior de ese correo.
app.MapPost("/password/forgot", async (ForgotPasswordRequest request, AppDbContext db, PasswordResetLimiter limiter,
    IPasswordResetMailer mailer, ILogger<Program> logger) =>
{
    if (string.IsNullOrWhiteSpace(request.Email))
        return Results.BadRequest(new { Success = false, Message = "El email es obligatorio.", Code = ErrorCodes.EmailRequired });

    var email = PasswordResetRules.NormalizeEmail(request.Email);
    if (!AccountRules.IsValidEmail(email))
        return Results.BadRequest(new { Success = false, Message = "El correo no es válido.", Code = ErrorCodes.InvalidEmail });

    if (!limiter.TryForgot(email))
        return Results.Json(new { Success = false, Message = RateLimits.RejectedMessage, Code = ErrorCodes.RateLimited },
            statusCode: StatusCodes.Status429TooManyRequests);

    var user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email);
    var emailHash = PasswordResetRules.HashEmail(email);
    var now = DateTime.UtcNow;

    var oldRows = await db.PasswordResetCodes
        .Where(c => (c.EmailHash == emailHash && c.Purpose == PasswordResetRules.PurposePasswordReset)
                    || c.ExpiresAt < now - PasswordResetRules.KeepExpired)
        .ToListAsync();
    db.PasswordResetCodes.RemoveRange(oldRows);

    var code = PasswordResetRules.NewCode();
    db.PasswordResetCodes.Add(new PasswordResetCode
    {
        EmailHash = emailHash,
        UserId = user?.Id,
        Purpose = PasswordResetRules.PurposePasswordReset,
        CodeHash = PasswordResetRules.HashCode(code),
        CreatedAt = now,
        ExpiresAt = now + PasswordResetRules.Lifetime
    });
    await db.SaveChangesAsync();

    if (user != null)
    {
        // El envío va aparte para que la respuesta tarde lo mismo con y sin cuenta.
        bool english = string.Equals(request.Language?.Trim(), "en", StringComparison.OrdinalIgnoreCase);
        var to = user.Email;
        _ = Task.Run(async () =>
        {
            try
            {
                await mailer.SendCodeAsync(to, code, english);
            }
            catch (Exception e)
            {
                logger.LogError("No se pudo enviar el correo de recuperación: {Error}", e.GetType().Name);
            }
        });
    }

    return Results.Ok(new { Success = true, Message = PasswordResetRules.ForgotMessage });
}).RequireRateLimiting(RateLimits.PasswordForgot);

// Cambia la contraseña con el código. Con las mismas reglas de contraseña que el registro. Un
// código fallido suma un intento; al quinto deja de valer y hay que pedir otro.
app.MapPost("/password/reset", async (ResetPasswordRequest request, AppDbContext db, PasswordResetLimiter limiter) =>
{
    if (string.IsNullOrWhiteSpace(request.Email))
        return Results.BadRequest(new { Success = false, Message = "El email es obligatorio.", Code = ErrorCodes.EmailRequired });

    if (string.IsNullOrWhiteSpace(request.Code))
        return Results.BadRequest(new { Success = false, Message = "El código es obligatorio.", Code = ErrorCodes.CodeRequired });

    if (string.IsNullOrEmpty(request.NewPassword))
        return Results.BadRequest(new { Success = false, Message = "La contraseña es obligatoria.", Code = ErrorCodes.PasswordRequired });

    if (!AccountRules.IsValidPassword(request.NewPassword))
        return Results.BadRequest(new { Success = false, Message = "La contraseña debe tener entre 8 y 128 caracteres.", Code = ErrorCodes.InvalidPassword });

    var email = PasswordResetRules.NormalizeEmail(request.Email);
    if (!limiter.TryReset(email))
        return Results.Json(new { Success = false, Message = RateLimits.RejectedMessage, Code = ErrorCodes.RateLimited },
            statusCode: StatusCodes.Status429TooManyRequests);

    var emailHash = PasswordResetRules.HashEmail(email);
    var entry = await db.PasswordResetCodes
        .Where(c => c.EmailHash == emailHash && c.Purpose == PasswordResetRules.PurposePasswordReset)
        .OrderByDescending(c => c.CreatedAt)
        .FirstOrDefaultAsync();

    var invalid = Results.BadRequest(new { Success = false, Message = "El código no es correcto.", Code = ErrorCodes.InvalidCode });
    if (entry == null)
        return invalid;

    if (entry.UsedAt != null)
        return Results.BadRequest(new { Success = false, Message = "Ese código ya se ha usado. Pide otro.", Code = ErrorCodes.CodeUsed });

    if (entry.ExpiresAt <= DateTime.UtcNow)
        return Results.BadRequest(new { Success = false, Message = "El código ha caducado. Pide otro.", Code = ErrorCodes.CodeExpired });

    var tooMany = Results.BadRequest(new { Success = false, Message = "Demasiados intentos con este código. Pide otro.", Code = ErrorCodes.TooManyAttempts });
    if (entry.Attempts >= PasswordResetRules.MaxAttempts)
        return tooMany;

    var code = request.Code.Trim();
    if (!PasswordResetRules.IsWellFormed(code) || !PasswordResetRules.VerifyCode(entry.CodeHash, code))
    {
        entry.Attempts++;
        await db.SaveChangesAsync();
        return entry.Attempts >= PasswordResetRules.MaxAttempts ? tooMany : invalid;
    }

    // Código correcto. Una fila sin usuario nunca llega aquí (su código no se envía), pero por si acaso.
    var user = entry.UserId is int userId ? await db.Users.FirstOrDefaultAsync(u => u.Id == userId) : null;
    if (user == null)
        return invalid;

    user.PasswordHash = new PasswordHasher<User>().HashPassword(user, request.NewPassword);
    user.SessionVersion++; // cierra las sesiones abiertas en cualquier dispositivo (issue #326)
    entry.UsedAt = DateTime.UtcNow;
    var pendingTwoFactor = await db.PasswordResetCodes
        .Where(c => c.UserId == user.Id && c.Purpose == PasswordResetRules.PurposeTwoFactorLogin)
        .ToListAsync();
    db.PasswordResetCodes.RemoveRange(pendingTwoFactor);
    await db.SaveChangesAsync();
    await WebSocketHandler.DisconnectUserAsync(user.Username);

    return Results.Ok(new { Success = true, Message = "Contraseña cambiada. Ya puedes iniciar sesión." });
}).RequireRateLimiting(RateLimits.PasswordReset);

// ── RANKING ──────────────────────────────────────────────────────────────────

app.MapPost("/match/result", async (MatchResultRequest request, ClaimsPrincipal user, AppDbContext db) =>
{
    // El resultado siempre es del usuario del token, nunca del id que llegue en el cuerpo (issue #288).
    var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)!.Value);

    // Resultado imposible con los datos del juego: no se guarda (ver MatchResultRules).
    if (!MatchResultRules.IsValid(request.BestWave, request.Score))
        return Results.BadRequest(new { Success = false, Message = "Resultado de partida no válido.", Code = ErrorCodes.ScoreRejected });

    var session = new GameSession
    {
        RoomId = $"solo_{userId}_{DateTime.UtcNow.Ticks}",
        Player1Id = userId,
        Player2Id = userId,
        WinnerId = null,
        StartedAt = DateTime.UtcNow,
        EndedAt = DateTime.UtcNow,
        Status = "finished"
    };

    db.GameSessions.Add(session);
    await db.SaveChangesAsync();

    db.GameResults.Add(new GameResult
    {
        UserId = userId,
        GameSessionId = session.Id,
        Won = false,
        RoundsWon = request.BestWave,
        RoundsLost = 0,
        Score = request.Score,
        PlayedAt = DateTime.UtcNow
    });

    await db.SaveChangesAsync();

    var earned = DiamondRules.EarnedFor(request.Score);
    var total = await DiamondRules.ChangeAsync(db, userId, earned);
    return Results.Ok(new { Success = true, DiamondsEarned = earned, Diamonds = total });
}).RequireAuthorization().RequireRateLimiting(RateLimits.MatchResult);

// Saldo de diamantes (issue #201).
app.MapGet("/me/diamonds", async (ClaimsPrincipal user, AppDbContext db) =>
{
    var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)!.Value);
    return Results.Ok(new { Diamonds = await db.Users.Where(u => u.Id == userId).Select(u => u.Diamonds).FirstAsync() });
}).RequireAuthorization().RequireRateLimiting(RateLimits.Session);

// Tienda de skins (issue #115): catálogo con lo que ya tiene el jugador y su saldo.
app.MapGet("/shop/skins", async (ClaimsPrincipal user, AppDbContext db) =>
{
    var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)!.Value);
    var owned = await db.UserSkins.Where(s => s.UserId == userId).Select(s => s.SkinId).ToListAsync();
    var diamonds = await db.Users.Where(u => u.Id == userId).Select(u => u.Diamonds).FirstAsync();
    return Results.Ok(new
    {
        Diamonds = diamonds,
        Skins = SkinCatalog.All.Select(s => new { s.Id, s.Character, s.Price, Owned = owned.Contains(s.Id) })
    });
}).RequireAuthorization().RequireRateLimiting(RateLimits.Session);

app.MapPost("/shop/skins/unlock", async (UnlockSkinRequest request, ClaimsPrincipal user, AppDbContext db) =>
{
    static IResult Error(string message, string code) => Results.BadRequest(new { Success = false, Message = message, Code = code });

    var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)!.Value);
    var skin = SkinCatalog.Find(request.SkinId);
    if (skin == null)
        return Error("Esa skin no existe.", ErrorCodes.SkinNotFound);
    if (await db.UserSkins.AnyAsync(s => s.UserId == userId && s.SkinId == skin.Id))
        return Error("Ya tienes esa skin.", ErrorCodes.SkinAlreadyOwned);

    // La skin y el cobro se guardan juntos: o los dos o ninguno.
    db.UserSkins.Add(new UserSkin { UserId = userId, SkinId = skin.Id });
    int? diamonds;
    try
    {
        diamonds = await DiamondRules.ChangeAsync(db, userId, -skin.Price);
    }
    catch (DbUpdateException e) when (e is not DbUpdateConcurrencyException)
    {
        // Dos compras iguales a la vez: la segunda choca con la clave y no cobra.
        return Error("Ya tienes esa skin.", ErrorCodes.SkinAlreadyOwned);
    }

    return diamonds == null
        ? Error("No tienes diamantes suficientes.", ErrorCodes.NotEnoughDiamonds)
        : Results.Ok(new { Success = true, SkinId = skin.Id, Diamonds = diamonds });
}).RequireAuthorization().RequireRateLimiting(RateLimits.Session);

app.MapGet("/ranking", async (AppDbContext db) =>
{
    var ranking = await db.GameResults
    .GroupBy(r => r.UserId)
    .Select(g => new
    {
        UserId = g.Key,
        Username = g.First().User.Username,
        BestWave = g.Max(r => r.RoundsWon),
        Score = g.Max(r => r.Score)
    })
    .OrderByDescending(r => r.Score)
    .ThenByDescending(r => r.BestWave)
    .Take(10)
    .ToListAsync();

    return Results.Ok(ranking);
}).RequireRateLimiting(RateLimits.Public);

// ── AMIGOS ───────────────────────────────────────────────────────────────────

app.MapPost("/friends/request/{username}", async (string username, ClaimsPrincipal user, AppDbContext db) =>
{
    var requesterId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)!.Value);

    var addressee = await db.Users.FirstOrDefaultAsync(u => u.Username == username);
    if (addressee == null)
        return Results.BadRequest(new { Success = false, Message = "Usuario no encontrado.", Code = ErrorCodes.UserNotFound });

    if (addressee.Id == requesterId)
        return Results.BadRequest(new { Success = false, Message = "No puedes añadirte a ti mismo.", Code = ErrorCodes.CannotAddSelf });

    var exists = await db.Friendships.AnyAsync(f =>
        (f.RequesterId == requesterId && f.AddresseeId == addressee.Id) ||
        (f.RequesterId == addressee.Id && f.AddresseeId == requesterId));

    if (exists)
        return Results.BadRequest(new { Success = false, Message = "Ya existe una solicitud entre estos usuarios.", Code = ErrorCodes.RequestExists });

    db.Friendships.Add(new Friendship
    {
        RequesterId = requesterId,
        AddresseeId = addressee.Id,
        Status = FriendshipStatus.Pending
    });

    await db.SaveChangesAsync();

    return Results.Ok(new { Success = true, Message = "Solicitud enviada." });
}).RequireAuthorization().RequireRateLimiting(RateLimits.Session);

app.MapPost("/friends/accept/{requesterId}", async (int requesterId, ClaimsPrincipal user, AppDbContext db) =>
{
    var addresseeId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)!.Value);

    var friendship = await db.Friendships.FirstOrDefaultAsync(f =>
        f.RequesterId == requesterId && f.AddresseeId == addresseeId && f.Status == FriendshipStatus.Pending);

    if (friendship == null)
        return Results.NotFound(new { Success = false, Message = "Solicitud no encontrada.", Code = ErrorCodes.RequestNotFound });

    friendship.Status = FriendshipStatus.Accepted;
    await db.SaveChangesAsync();

    return Results.Ok(new { Success = true, Message = "Solicitud aceptada." });
}).RequireAuthorization().RequireRateLimiting(RateLimits.Session);

app.MapGet("/friends/online", async (ClaimsPrincipal user, AppDbContext db) =>
{
    var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)!.Value);

    var friends = await db.Friendships
        .Where(f => (f.RequesterId == userId || f.AddresseeId == userId) && f.Status == FriendshipStatus.Accepted)
        .Select(f => f.RequesterId == userId ? f.Addressee.Username : f.Requester.Username)
        .ToListAsync();

    var onlineFriends = friends.Where(f => WebSocketHandler.IsUserOnline(f)).ToList();

    return Results.Ok(onlineFriends);
}).RequireAuthorization().RequireRateLimiting(RateLimits.Session);

// ── USUARIOS ─────────────────────────────────────────────────────────────────

app.MapGet("/users/{username}", async (string username, AppDbContext db) =>
{
    var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username);
    if (user == null) return Results.NotFound();
    return Results.Ok(new { userId = user.Id, username = user.Username });
}).RequireAuthorization().RequireRateLimiting(RateLimits.Session);

// ── WEBSOCKET ────────────────────────────────────────────────────────────────

app.Map("/ws", WebSocketHandler.Handle).RequireRateLimiting(RateLimits.Public);

// Solo en local: en produccion no se expone quien esta conectado (issue #281).
if (app.Environment.IsDevelopment())
    app.MapGet("/debug/online", () => Results.Ok(WebSocketHandler.GetOnlineUsers()));

app.Run();

// Respuesta de sesión iniciada, igual con contraseña y con Google.
LoginResponse LoggedIn(User user, string message) => new()
{
    Success = true,
    Message = message,
    UserId = user.Id,
    Username = user.Username,
    Email = user.Email,
    Token = SessionTokens.Create(user, builder.Configuration),
    TwoFactorEnabled = user.TwoFactorEnabled
};

// Para las pruebas de integración (WebApplicationFactory).
public partial class Program;