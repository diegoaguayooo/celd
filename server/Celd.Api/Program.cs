using System.Security.Claims;
using Celd.Api.Auth;
using Celd.Api.Data;
using Celd.Api.Errors;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Hardening: el API solo recibe JSON pequeño (login, reservar). Un body grande se rechaza antes de leerlo.
const long MaxRequestBodyBytes = 64 * 1024;
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = MaxRequestBodyBytes);

// Hardening (fail fast): en producción el API no arranca sin su configuración obligatoria,
// en vez de arrancar "sano" y fallar en la primera petición.
if (builder.Environment.IsProduction() && string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("Celd")))
{
    throw new InvalidOperationException("Falta ConnectionStrings__Celd en el entorno de producción.");
}

// ADR-004 (fail fast): en producción no se arranca con una contraseña demo configurada que sea débil.
if (builder.Environment.IsProduction() && Seed.WeakPasswordKeys(builder.Configuration) is { Count: > 0 } weak)
{
    throw new InvalidOperationException(
        $"Contraseñas demo demasiado cortas (mínimo {Seed.MinPasswordLength} caracteres): {string.Join(", ", weak)}.");
}

// La cadena de conexión se resuelve al crear cada DbContext (no al arrancar), para que las
// pruebas puedan cambiarla. Nunca va en el repo: ConnectionStrings__Celd por variable de entorno.
builder.Services.AddDbContext<CeldDbContext>((sp, options) =>
    CeldDbContext.ConfigureNpgsql(options, CeldDbContext.RuntimeConnectionString(sp.GetRequiredService<IConfiguration>())));

var cookieSecure = builder.Environment.IsProduction() ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;

// FR-AUT-001/002, BR-AUT-001, NFR-SEC-002: cookie de sesión validada por el servidor. Sin JWT.
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "celd.auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = cookieSecure;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(60); // Q-10 (suposición)
        options.SlidingExpiration = true;
        options.Events = new CookieAuthenticationEvents
        {
            // Una API responde 401/403 con ProblemDetails; nunca redirige a una página de login.
            OnRedirectToLogin = ctx => Problems.WriteAsync(ctx.HttpContext, StatusCodes.Status401Unauthorized, Problems.Unauthenticated, "Necesitas iniciar sesión."),
            OnRedirectToAccessDenied = ctx => Problems.WriteAsync(ctx.HttpContext, StatusCodes.Status403Forbidden, Problems.Forbidden, "Tu rol no permite esta acción."),

            // FR-AUT-002 / Q-17: en cada request se compara el SecurityStamp de la cookie con la BD.
            // El logout rota el stamp, así una copia de la cookie tomada antes del logout deja de servir.
            OnValidatePrincipal = async ctx =>
            {
                var principal = ctx.Principal;
                var idRaw = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                var stamp = principal?.FindFirstValue(CurrentUser.SecurityStampClaim);
                var db = ctx.HttpContext.RequestServices.GetRequiredService<CeldDbContext>();

                // ADR-004: vida máxima absoluta de la sesión. La renovación deslizante de la cookie no la extiende:
                // una cookie robada y usada sin parar deja de servir igual (por defecto 8 h; Q-10).
                var maxMinutes = ctx.HttpContext.RequestServices.GetRequiredService<IConfiguration>()
                    .GetValue("Auth:AbsoluteSessionMinutes", 8 * 60);
                var withinLifetime = long.TryParse(principal?.FindFirstValue(CurrentUser.IssuedAtClaim), out var issued)
                                     && DateTimeOffset.FromUnixTimeSeconds(issued).AddMinutes(maxMinutes) > DateTimeOffset.UtcNow;

                var valid = withinLifetime
                            && Guid.TryParse(idRaw, out var userId)
                            && stamp is not null
                            && await db.Users.AnyAsync(u => u.Id == userId && u.SecurityStamp == stamp);

                if (!valid)
                {
                    ctx.RejectPrincipal();
                    await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                }
            },
        };
    });

builder.Services.AddAuthorization();

// ADR-004 / ADR-006: límites de intentos (login por IP, crear reservas por usuario) → 429 + ProblemDetails
// "rate-limited". Viven en Auth/RateLimits.cs con el contador en PostgreSQL, compartido por todas las instancias;
// ya no se usa el middleware en memoria de ASP.NET Core, que contaba por instancia.

// H5-09: llaves de Data Protection compartidas por todas las instancias (en la BD, schema celd).
builder.Services.AddDataProtection()
    .SetApplicationName("celd")
    .PersistKeysToDbContext<CeldDbContext>();

// Observabilidad: /api/health responde 200 si el API y la base de datos responden, 503 si no.
builder.Services.AddHealthChecks().AddDbContextCheck<CeldDbContext>("database");

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "celd.csrf";
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = cookieSecure;
});

builder.Services
    .AddControllers(options =>
    {
        // Order 1: corre DESPUÉS de [Authorize], así un anónimo recibe 401 y un rol incorrecto 403
        // antes que el error de CSRF.
        options.Filters.Add<RequireAntiforgeryFilter>(order: 1);
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        // FR-ERR-001: errores de validación del modelo con el mismo formato.
        options.InvalidModelStateResponseFactory = ctx =>
        {
            var errors = string.Join(" ", ctx.ModelState
                .Where(kv => kv.Value is { Errors.Count: > 0 })
                .Select(kv => $"{kv.Key}: {string.Join(", ", kv.Value!.Errors.Select(e => e.ErrorMessage))}"));
            return Problems.ValidationResult("La petición no es válida.", errors);
        };
    });

var app = builder.Build();

// Hardening: cabeceras de seguridad en TODAS las respuestas, también las de error (OnStarting corre
// después de que el manejador de excepciones limpia la respuesta). El API solo devuelve JSON:
// no se puede incrustar en un iframe, no se adivina el tipo de contenido y nada se guarda en caché.
app.Use((ctx, next) =>
{
    ctx.Response.OnStarting(() =>
    {
        var h = ctx.Response.Headers;
        h["X-Content-Type-Options"] = "nosniff";
        h["X-Frame-Options"] = "DENY";
        h["Referrer-Policy"] = "no-referrer";
        h["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
        h["Cache-Control"] = "no-store";
        h["Cross-Origin-Resource-Policy"] = "same-origin";
        h["Cross-Origin-Opener-Policy"] = "same-origin";
        return Task.CompletedTask;
    });
    return next();
});

// El límite de Kestrel no aplica detrás de todos los servidores (p. ej. el TestServer de las pruebas):
// si el cliente declara un body más grande, se rechaza aquí con 413 sin leerlo (IT-SEC-03).
app.Use((ctx, next) =>
    ctx.Request.ContentLength > MaxRequestBodyBytes
        ? Problems.WriteAsync(ctx, StatusCodes.Status413PayloadTooLarge, Problems.Validation, "La petición no es válida o es demasiado grande.")
        : next());

if (app.Environment.IsProduction())
{
    // HTTPS lo termina la plataforma (ADR-002); con ASPNETCORE_FORWARDEDHEADERS_ENABLED=true el API
    // sabe que la petición original fue HTTPS y manda HSTS. La cookie ya es Secure en producción.
    app.UseHsts();
}

// FR-ERR-001: cualquier excepción no controlada → 500 sin detalles internos.
// Una petición mal formada o demasiado grande (Kestrel la corta al leer el body) es culpa del cliente:
// sale con su 4xx (p. ej. 413) y type "validation", no como 500.
app.UseExceptionHandler(errorApp => errorApp.Run(ctx =>
{
    var error = ctx.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
    return error is BadHttpRequestException bad
        ? Problems.WriteAsync(ctx, bad.StatusCode, Problems.Validation, "La petición no es válida o es demasiado grande.")
        : Problems.WriteAsync(ctx, StatusCodes.Status500InternalServerError, Problems.ServerError, "Ocurrió un error interno. No se aplicó ningún cambio parcial.");
}));

// Respuestas 4xx sin cuerpo (ruta inexistente, método no permitido) también salen como ProblemDetails.
app.UseStatusCodePages(async ctx =>
{
    var http = ctx.HttpContext;
    if (http.Response.HasStarted || http.Response.ContentLength is > 0 || !http.Request.Path.StartsWithSegments("/api"))
    {
        return;
    }

    var status = http.Response.StatusCode;
    var (type, title) = status switch
    {
        StatusCodes.Status404NotFound => (Problems.NotFound, "El recurso no existe."),
        StatusCodes.Status405MethodNotAllowed => (Problems.Validation, "Método no permitido en este recurso."),
        StatusCodes.Status401Unauthorized => (Problems.Unauthenticated, "Necesitas iniciar sesión."),
        StatusCodes.Status403Forbidden => (Problems.Forbidden, "No tienes permiso."),
        _ => (Problems.Validation, "La petición no es válida."),
    };
    await Problems.WriteAsync(http, status, type, title);
});

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Salud y versión: públicas y sin datos sensibles. /api/version identifica el commit desplegado
// (NFR-DEP-001, AC-15): el SHA llega como variable de entorno Release__Sha al construir la imagen.
app.MapHealthChecks("/api/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    ResponseWriter = (ctx, report) => ctx.Response.WriteAsJsonAsync(new { status = report.Status.ToString() }),
}).AllowAnonymous();
app.MapGet("/api/version", (IConfiguration config) => Results.Ok(new
{
    sha = config["Release:Sha"] ?? "dev",
    environment = app.Environment.EnvironmentName,
})).AllowAnonymous();

// Migraciones + seed al arrancar (ADR-003), bajo un candado de PostgreSQL: si varias instancias arrancan
// a la vez (Vercel escala solo), solo una migra y siembra; las demás esperan y luego no tienen nada que hacer.
using (var scope = app.Services.CreateScope())
{
    // El arranque usa la conexión "de sesión" tal cual (candado, migraciones, seed); las peticiones usan
    // la de RuntimeConnectionString (en Supabase, el transaction pooler). Ver docs/operaciones.md §2.
    var startupOptions = new DbContextOptionsBuilder<CeldDbContext>();
    CeldDbContext.ConfigureNpgsql(startupOptions, CeldDbContext.StartupConnectionString(app.Configuration));
    await using var db = new CeldDbContext(startupOptions.Options);
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Celd.Startup");
    await DatabaseInitializer.InitializeAsync(
        db,
        migrate: app.Configuration.GetValue("Database:MigrateOnStartup", true),
        seed: async ct =>
        {
            await Seed.RunAsync(db, app.Configuration, logger, ct);

            // H5-09: la primera llave de Data Protection se crea aquí, dentro del candado, y no en la
            // primera petición: así dos instancias nuevas no crean cada una su propia llave a la vez.
            var keys = app.Services.GetRequiredService<Microsoft.AspNetCore.DataProtection.KeyManagement.IKeyManager>();
            if (!keys.GetAllKeys().Any(k => !k.IsRevoked && k.ExpirationDate > DateTimeOffset.UtcNow.AddDays(7)))
            {
                keys.CreateNewKey(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(90));
                logger.LogInformation("Se creó la llave de Data Protection compartida.");
            }
        },
        logger);
}

app.Run();

/// <summary>Visible para WebApplicationFactory en las pruebas de integración.</summary>
public partial class Program { }
