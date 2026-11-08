using System.Security.Claims;
using Celd.Api.Auth;
using Celd.Api.Data;
using Celd.Api.Errors;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// La cadena de conexión se resuelve al crear cada DbContext (no al arrancar), para que las
// pruebas puedan cambiarla. Nunca va en el repo: ConnectionStrings__Celd por variable de entorno.
builder.Services.AddDbContext<CeldDbContext>((sp, options) =>
{
    var cs = sp.GetRequiredService<IConfiguration>().GetConnectionString("Celd")
             ?? throw new InvalidOperationException("Falta la configuración ConnectionStrings:Celd.");
    options.UseNpgsql(cs);
});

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

                var valid = Guid.TryParse(idRaw, out var userId)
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

// FR-ERR-001: cualquier excepción no controlada → 500 sin detalles internos.
app.UseExceptionHandler(errorApp => errorApp.Run(ctx =>
    Problems.WriteAsync(ctx, StatusCodes.Status500InternalServerError, Problems.ServerError, "Ocurrió un error interno. No se aplicó ningún cambio parcial.")));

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

// Esquema + seed al arrancar (ver docs/week2: no hay migraciones todavía, es una deuda conocida).
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<CeldDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Celd.Startup");
    await DatabaseInitializer.EnsureSchemaAsync(db, logger);
    await Seed.RunAsync(db, app.Configuration, logger);
}

app.Run();

/// <summary>Visible para WebApplicationFactory en las pruebas de integración.</summary>
public partial class Program { }
