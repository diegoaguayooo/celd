using System.Data;
using System.Globalization;
using Celd.Api.Data;
using Celd.Api.Errors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Celd.Api.Auth;

/// <summary>
/// ADR-004 y ADR-006: límites de intentos por ventana de 1 minuto, con el contador en PostgreSQL.
///
/// Por qué en la BD y no en memoria (ADR-006): en Vercel el API corre en varias instancias y el middleware
/// de ASP.NET Core cuenta por instancia. El 7 dic 2026, 70 logins seguidos contra producción alternaban 401
/// y 429: cada instancia tenía su propio contador. La tabla "ThrottleCounters" la comparten todas.
///
/// Es infraestructura, como RequireAntiforgeryFilter: no decide reglas de negocio, solo frena el abuso
/// automatizado. Cada acción la llama explícitamente al empezar (Profile A: se lee en la acción).
/// </summary>
public static class RateLimits
{
    public const int DefaultLoginPerMinute = 20;
    public const int DefaultReservationsPerMinute = 30;

    /// <summary>Largo de la ventana. En producción, 60 s; las pruebas lo alargan para no cruzar el borde de una ventana.</summary>
    public const int DefaultWindowSeconds = 60;

    /// <summary>Resultado de pedir un permiso: si se permite, el contador actual y la ventana que lo cuenta.</summary>
    public sealed record Lease(bool Allowed, string Key, DateTime WindowStartUtc, int Count, int RetryAfterSeconds);

    /// <summary>Login: por IP del cliente.</summary>
    public static string LoginKey(HttpContext http) => "login-ip:" + ClientIp(http);

    /// <summary>
    /// H7-10: IP real del cliente. Detrás de Vercel, RemoteIpAddress (incluso con ForwardedHeaders) es la IP de un
    /// proxy interno: el 7 dic 2026, una conexión IPv4 y otra IPv6 de la misma máquina compartían el contador, o sea
    /// que el límite valía para todos a la vez. Con RateLimiting:ClientIpHeader se usa la cabecera que pone la
    /// plataforma con la IP del cliente (en Vercel, x-vercel-forwarded-for, que la plataforma sobrescribe). Solo se
    /// configura en un entorno donde el API no es alcanzable sin pasar por esa plataforma; sin configurar, se
    /// ignora cualquier cabecera y se usa la conexión.
    /// </summary>
    public static string ClientIp(HttpContext http)
    {
        var header = http.RequestServices.GetRequiredService<IConfiguration>()["RateLimiting:ClientIpHeader"];
        if (!string.IsNullOrWhiteSpace(header)
            && http.Request.Headers.TryGetValue(header, out var values)
            && System.Net.IPAddress.TryParse(values.ToString().Split(',')[0].Trim(), out var fromHeader))
        {
            return fromHeader.ToString();
        }

        return http.Connection.RemoteIpAddress?.ToString() ?? "desconocida";
    }

    /// <summary>Crear reservas: por usuario de la sesión (BR-AUT-001: la identidad sale de la cookie).</summary>
    public static string ReservationsKey(Guid studentId) => "reservations-user:" + studentId.ToString("N");

    public static int Limit(IConfiguration config, string key, int fallback) => Math.Max(1, config.GetValue(key, fallback));

    public static int WindowSeconds(IConfiguration config) =>
        Math.Clamp(config.GetValue("RateLimiting:WindowSeconds", DefaultWindowSeconds), 1, 86_400);

    /// <summary>
    /// Suma 1 al contador de la ventana actual de forma atómica (INSERT … ON CONFLICT … RETURNING) y dice si
    /// todavía cabe. La hora de la ventana la pone PostgreSQL, así todas las instancias usan el mismo reloj.
    /// </summary>
    public static async Task<Lease> AcquireAsync(CeldDbContext db, string key, int limit, int windowSeconds, CancellationToken ct)
    {
        const string sql = """
            INSERT INTO celd."ThrottleCounters" ("Key", "WindowStart", "Count")
            VALUES (@key, date_bin(@seconds * interval '1 second', now() AT TIME ZONE 'UTC', TIMESTAMP '2000-01-01'), 1)
            ON CONFLICT ("Key", "WindowStart") DO UPDATE SET "Count" = celd."ThrottleCounters"."Count" + 1
            RETURNING "WindowStart", "Count",
                      CEIL(EXTRACT(EPOCH FROM ("WindowStart" + @seconds * interval '1 second' - (now() AT TIME ZONE 'UTC'))))::int;
            """;

        DateTime windowStart;
        int count;
        int secondsLeft;
        await using (var cmd = await CommandAsync(db, sql, ct))
        {
            cmd.Parameters.AddWithValue("key", key);
            cmd.Parameters.AddWithValue("seconds", windowSeconds);
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            await reader.ReadAsync(ct);
            windowStart = reader.GetDateTime(0);
            count = reader.GetInt32(1);
            secondsLeft = reader.GetInt32(2);
        }

        if (count == 1)
        {
            // Primera petición de esta ventana para esta llave: se aprovecha para borrar ventanas viejas
            // (las que terminaron hace más de 10 minutos).
            await using var cleanup = await CommandAsync(db, """
                DELETE FROM celd."ThrottleCounters"
                WHERE "WindowStart" < (now() AT TIME ZONE 'UTC') - @seconds * interval '1 second' - interval '10 minutes'
                """, ct);
            cleanup.Parameters.AddWithValue("seconds", windowSeconds);
            await cleanup.ExecuteNonQueryAsync(ct);
        }

        return new Lease(count <= limit, key, windowStart, count, Math.Clamp(secondsLeft, 1, windowSeconds));
    }

    /// <summary>
    /// Devuelve el permiso. Se usa con un login correcto: así solo los intentos fallidos gastan el límite y una
    /// red con muchas personas (la del campus) no se bloquea por iniciar sesión bien.
    /// </summary>
    public static async Task ReleaseAsync(CeldDbContext db, Lease lease, CancellationToken ct)
    {
        await using var cmd = await CommandAsync(db, """
            UPDATE celd."ThrottleCounters" SET "Count" = "Count" - 1
            WHERE "Key" = @key AND "WindowStart" = @window AND "Count" > 0
            """, ct);
        cmd.Parameters.AddWithValue("key", lease.Key);
        cmd.Parameters.AddWithValue("window", lease.WindowStartUtc);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    /// <summary>FR-ERR-001: el 429 también sale como ProblemDetails, con su categoría y Retry-After.</summary>
    public static ObjectResult Rejected(HttpContext http, Lease lease)
    {
        LogRejected(http, lease);
        http.Response.Headers.RetryAfter = lease.RetryAfterSeconds.ToString(CultureInfo.InvariantCulture);
        return Problems.Result(StatusCodes.Status429TooManyRequests, Problems.RateLimited,
            "Demasiados intentos. Espera un momento y vuelve a intentarlo.");
    }

    /// <summary>
    /// Monitoreo de abuso (feedback del Day 6) y diagnóstico de H7-10: cada 429 queda en el log con la llave y las
    /// cabeceras de IP que llegaron. Nunca se guarda una IP: solo una huella (8 caracteres de su SHA-256), que sirve
    /// para comparar si dos peticiones vienen del mismo cliente sin exponer la dirección.
    /// </summary>
    private static void LogRejected(HttpContext http, Lease lease)
    {
        var logger = http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Celd.RateLimits");
        var headers = string.Join(" ", http.Request.Headers
            .Where(h => h.Key.Contains("forwarded", StringComparison.OrdinalIgnoreCase)
                        || h.Key.Contains("ip", StringComparison.OrdinalIgnoreCase)
                        || h.Key.Equals("x-original-for", StringComparison.OrdinalIgnoreCase))
            .OrderBy(h => h.Key, StringComparer.OrdinalIgnoreCase)
            .Select(h => $"{h.Key.ToLowerInvariant()}=[{string.Join(",", h.Value.ToString().Split(',').Select(v => Fingerprint(v.Trim())))}]"));
        logger.LogWarning("Intentos frenados (429): llave {Key}, conteo {Count}; conexión {Remote}; cabeceras {Headers}",
            Fingerprint(lease.Key), lease.Count, Fingerprint(http.Connection.RemoteIpAddress?.ToString() ?? ""), headers);
    }

    private static string Fingerprint(string value) =>
        value.Length == 0 ? "-" : Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value)))[..8].ToLowerInvariant();

    private static async Task<NpgsqlCommand> CommandAsync(CeldDbContext db, string sql, CancellationToken ct)
    {
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            // EF Core cierra la conexión cuando el DbContext se libera al final del request.
            await db.Database.OpenConnectionAsync(ct);
        }

        var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Transaction = (NpgsqlTransaction?)db.Database.CurrentTransaction?.GetDbTransaction();
        return cmd;
    }
}
