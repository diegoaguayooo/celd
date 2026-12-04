using System.Globalization;
using System.Threading.RateLimiting;
using Celd.Api.Errors;
using Microsoft.AspNetCore.RateLimiting;

namespace Celd.Api.Auth;

/// <summary>
/// ADR-004: límites de intentos por ventana de tiempo (middleware estándar de ASP.NET Core). Es infraestructura,
/// como RequireAntiforgeryFilter: no decide reglas de negocio, solo frena el abuso automatizado.
/// Los valores salen de configuración en cada partición nueva, así cada entorno (y cada prueba) puede ajustarlos.
/// Límite por instancia del API: con varias instancias el tope efectivo se multiplica (ver ADR-004).
/// </summary>
public static class RateLimits
{
    /// <summary>Login: por IP del cliente (la que deja ForwardedHeaders detrás de la plataforma).</summary>
    public const string Login = "login";

    /// <summary>Crear reservas: por usuario de la sesión (BR-AUT-001: la identidad sale de la cookie).</summary>
    public const string Reservations = "reservations";

    public const int DefaultLoginPerMinute = 20;
    public const int DefaultReservationsPerMinute = 30;

    public static void Configure(RateLimiterOptions options)
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

        // FR-ERR-001: también el 429 sale como ProblemDetails, con su categoría y Retry-After.
        options.OnRejected = async (context, _) =>
        {
            var http = context.HttpContext;
            var seconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
                ? (int)Math.Ceiling(retryAfter.TotalSeconds)
                : 60;
            http.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
            await Problems.WriteAsync(http, StatusCodes.Status429TooManyRequests, Problems.RateLimited,
                "Demasiados intentos. Espera un momento y vuelve a intentarlo.");
        };

        options.AddPolicy(Login, http => RateLimitPartition.GetFixedWindowLimiter(
            "ip:" + (http.Connection.RemoteIpAddress?.ToString() ?? "desconocida"),
            _ => Window(http, "RateLimiting:LoginPerMinute", DefaultLoginPerMinute)));

        options.AddPolicy(Reservations, http => RateLimitPartition.GetFixedWindowLimiter(
            "user:" + (http.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                       ?? http.Connection.RemoteIpAddress?.ToString() ?? "desconocido"),
            _ => Window(http, "RateLimiting:ReservationsPerMinute", DefaultReservationsPerMinute)));
    }

    private static FixedWindowRateLimiterOptions Window(HttpContext http, string key, int fallback) => new()
    {
        PermitLimit = Math.Max(1, http.RequestServices.GetRequiredService<IConfiguration>().GetValue(key, fallback)),
        Window = TimeSpan.FromMinutes(1),
        QueueLimit = 0,
        AutoReplenishment = true,
    };
}
