using System.Net;
using System.Net.Http.Json;
using Celd.Api.Contracts;
using Celd.Api.Domain;
using Celd.Api.Errors;
using Celd.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Celd.Api.Tests.Integration;

/// <summary>
/// Feedback del Day 6: límite de login que no bloquea a usuarios legítimos y que comparten todas las instancias
/// (ADR-006), y propiedad de las reservas centralizada en CurrentUser.OwnedBy (ADR-005). Contra PostgreSQL real.
/// </summary>
[Collection("postgres")]
public class ThrottleAndOwnershipTests(PostgresFixture fixture)
{
    private static readonly Dictionary<string, string?> SmallLoginLimit = new()
    {
        ["RateLimiting:LoginPerMinute"] = "3",
        ["RateLimiting:WindowSeconds"] = "3600",   // en producción 60 s; aquí 1 h para no cruzar el borde de la ventana
    };

    [Fact(DisplayName = "IT-SEC-07c el límite de login no bloquea a usuarios legítimos: los logins correctos no gastan intentos, otra red no se afecta y la cuenta no queda bloqueada")]
    public async Task Login_limit_does_not_block_legitimate_users()
    {
        await using var app = await CeldApp.StartAsync(fixture, SmallLoginLimit);

        // 1. Una red con mucha gente que entra bien (el campus): 8 logins correctos con límite 3 → todos entran.
        for (var i = 0; i < 8; i++)
        {
            var user = i % 2 == 0 ? "student1" : "student2";
            var password = i % 2 == 0 ? TestPasswords.Student1 : TestPasswords.Student2;
            Assert.Equal(HttpStatusCode.OK, (await app.NewClient("10.0.0.1").LoginAsync(user, password)).StatusCode);
        }

        // 2. Otra red falla 3 veces y queda frenada, aunque después use la contraseña correcta.
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await app.NewClient("10.0.0.2").LoginAsync("student1", "incorrecta-" + i)).StatusCode);
        }

        await Asserts.ProblemAsync(await app.NewClient("10.0.0.2").LoginAsync("student1", TestPasswords.Student1),
            HttpStatusCode.TooManyRequests, Problems.RateLimited);

        // 3. La cuenta atacada NO queda bloqueada: su dueño entra desde otra red (sin bloqueo de cuenta, ADR-004).
        Assert.Equal(HttpStatusCode.OK, (await app.NewClient("10.0.0.3").LoginAsync("student1", TestPasswords.Student1)).StatusCode);

        // 4. La red del paso 1 sigue sin bloqueo: lo que pasó en otra red no la afecta.
        Assert.Equal(HttpStatusCode.OK, (await app.NewClient("10.0.0.1").LoginAsync("staff1", TestPasswords.Staff)).StatusCode);
    }

    [Fact(DisplayName = "IT-SEC-07d el límite de login se comparte entre instancias del API (contador en PostgreSQL, ADR-006)")]
    public async Task Login_limit_is_shared_by_all_instances()
    {
        await using var first = await CeldApp.StartAsync(fixture, SmallLoginLimit);
        await using var second = CeldApp.Restart(first.ConnectionString, SmallLoginLimit);

        // 3 fallos repartidos entre dos instancias, desde la misma IP.
        Assert.Equal(HttpStatusCode.Unauthorized, (await first.NewClient("10.0.0.9").LoginAsync("student1", "x1")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await second.NewClient("10.0.0.9").LoginAsync("student1", "x2")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await first.NewClient("10.0.0.9").LoginAsync("student1", "x3")).StatusCode);

        // Con contadores por instancia (el defecto que se encontró en producción) aquí cada una llevaría 1 o 2 y dejaría pasar.
        await Asserts.ProblemAsync(await second.NewClient("10.0.0.9").LoginAsync("student1", "x4"), HttpStatusCode.TooManyRequests, Problems.RateLimited);
        await Asserts.ProblemAsync(await first.NewClient("10.0.0.9").LoginAsync("student1", TestPasswords.Student1), HttpStatusCode.TooManyRequests, Problems.RateLimited);

        // El contador vive en la BD y no guarda nada más que la llave y el número.
        var stored = await first.WithDbAsync(db => db.Database
            .SqlQueryRaw<int>("""SELECT "Count" AS "Value" FROM celd."ThrottleCounters" WHERE "Key" = 'login-ip:10.0.0.9'""")
            .SingleAsync());
        Assert.Equal(5, stored);
    }

    [Fact(DisplayName = "IT-SEC-07e la IP del cliente sale de la cabecera de la plataforma solo si está configurada (H7-10): clientes distintos tienen contadores distintos y sin configurar la cabecera se ignora")]
    public async Task Client_ip_header_is_used_only_when_configured()
    {
        var withHeader = new Dictionary<string, string?>(SmallLoginLimit) { ["RateLimiting:ClientIpHeader"] = "X-Client-IP-De-Prueba" };
        await using var app = await CeldApp.StartAsync(fixture, withHeader);

        async Task<HttpResponseMessage> FailFrom(string clientIp)
        {
            var client = app.NewClient("10.9.9.9");   // la "conexión" es siempre el mismo proxy, como en Vercel
            client.Http.DefaultRequestHeaders.Add("X-Client-IP-De-Prueba", clientIp + ", 10.9.9.9");
            return await client.LoginAsync("student1", "incorrecta");
        }

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await FailFrom("198.51.100.1")).StatusCode);
        }

        await Asserts.ProblemAsync(await FailFrom("198.51.100.1"), HttpStatusCode.TooManyRequests, Problems.RateLimited);
        // Otro cliente detrás del mismo proxy NO hereda el bloqueo (antes de H7-10 sí, porque se contaba por proxy).
        Assert.Equal(HttpStatusCode.Unauthorized, (await FailFrom("198.51.100.2")).StatusCode);

        // Sin la configuración, la cabecera no cuenta: nadie puede escapar del límite inventándose una IP.
        await using var plain = await CeldApp.StartAsync(fixture, SmallLoginLimit);
        for (var i = 0; i < 3; i++)
        {
            var client = plain.NewClient("10.9.9.8");
            client.Http.DefaultRequestHeaders.Add("X-Client-IP-De-Prueba", $"203.0.113.{i}");
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.LoginAsync("student1", "incorrecta")).StatusCode);
        }

        var spoofer = plain.NewClient("10.9.9.8");
        spoofer.Http.DefaultRequestHeaders.Add("X-Client-IP-De-Prueba", "203.0.113.99");
        await Asserts.ProblemAsync(await spoofer.LoginAsync("student1", "incorrecta"), HttpStatusCode.TooManyRequests, Problems.RateLimited);
    }

    [Fact(DisplayName = "IT-SEC-10 matriz de propiedad: otro Student no ve, no lista ni cancela una reserva ajena (404 sin datos) y nada cambia")]
    public async Task Other_student_cannot_reach_a_reservation_through_any_student_endpoint()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var owner = await app.LoginAsync("student1");
        var other = await app.LoginAsync("student2");

        var created = await owner.PostAsync("/api/reservations", new { equipmentItemId = await app.ItemIdAsync("CAM-01") });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var reservation = (await created.Content.ReadFromJsonAsync<ReservationDetail>())!;
        var ownerName = (await (await owner.GetAsync("/api/auth/me")).Content.ReadFromJsonAsync<MeResponse>())!.DisplayName;
        var eventsBefore = await app.WithDbAsync(db => db.ReservationHistoryEvents.CountAsync(e => e.ReservationId == reservation.Id));

        // Cada endpoint de Student que puede tocar una reserva, con el Id de una reserva ajena.
        var attempts = new (string Name, Func<Task<HttpResponseMessage>> Call)[]
        {
            ("GET detalle", () => other.GetAsync($"/api/reservations/{reservation.Id}")),
            ("POST cancelar", () => other.PostAsync($"/api/reservations/{reservation.Id}/cancel")),
        };
        foreach (var (name, call) in attempts)
        {
            var response = await call();
            var body = await response.Content.ReadAsStringAsync();
            await Asserts.ProblemAsync(response, HttpStatusCode.NotFound, Problems.NotFound);
            Assert.False(body.Contains(ownerName, StringComparison.OrdinalIgnoreCase), $"{name}: la respuesta revela al dueño");
            Assert.False(body.Contains(reservation.Id.ToString(), StringComparison.OrdinalIgnoreCase), $"{name}: la respuesta repite el Id");
        }

        // La lista propia del otro Student no la incluye.
        var mine = await other.GetAsync("/api/reservations/mine");
        Assert.Equal(HttpStatusCode.OK, mine.StatusCode);
        Assert.DoesNotContain(reservation.Id.ToString(), await mine.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        // Nada cambió: sigue Reserved y sin eventos nuevos.
        var (status, events) = await app.WithDbAsync(async db => (
            await db.Reservations.Where(r => r.Id == reservation.Id).Select(r => r.Status).SingleAsync(),
            await db.ReservationHistoryEvents.CountAsync(e => e.ReservationId == reservation.Id)));
        Assert.Equal(ReservationStatus.Reserved, status);
        Assert.Equal(eventsBefore, events);

        // Control: el dueño sí la ve.
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/reservations/{reservation.Id}")).StatusCode);
    }
}
