using System.Net;
using System.Net.Http.Json;
using Celd.Api.Contracts;
using Celd.Api.Data;
using Celd.Api.Domain;
using Celd.Api.Errors;
using Celd.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Celd.Api.Tests.Integration;

/// <summary>
/// ADR-004 (hardening) y CR-01 (límite de reservas activas, apagado por defecto). Contra PostgreSQL real:
/// el candado por Student de CR-01 es de PostgreSQL y no existe en un proveedor falso.
/// </summary>
[Collection("postgres")]
public class HardeningTests(PostgresFixture fixture)
{
    private static readonly string[] Items = { "CAM-01", "CAM-02", "CAM-03", "LAP-01", "LAP-02", "PRJ-01" };

    private static Task<HttpResponseMessage> ReserveAsync(ApiClient client, Guid itemId) =>
        client.PostAsync("/api/reservations", new { equipmentItemId = itemId });

    [Fact(DisplayName = "IT-SEC-07 login: al pasar el límite por IP responde 429 rate-limited con Retry-After (también si la contraseña es correcta)")]
    public async Task Login_is_rate_limited_per_ip()
    {
        // Ventana de 1 h en la prueba (en producción, 60 s): así la prueba nunca cruza el borde de una ventana.
        await using var app = await CeldApp.StartAsync(fixture, new Dictionary<string, string?> { ["RateLimiting:LoginPerMinute"] = "3", ["RateLimiting:WindowSeconds"] = "3600" });

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await app.NewClient().LoginAsync("student1", "incorrecta-" + i)).StatusCode);
        }

        var blocked = await app.NewClient().LoginAsync("student1", TestPasswords.Student1);
        await Asserts.ProblemAsync(blocked, HttpStatusCode.TooManyRequests, Problems.RateLimited);
        Assert.True(int.TryParse(blocked.Headers.GetValues("Retry-After").Single(), out var seconds) && seconds is > 0 and <= 3600);
    }

    [Fact(DisplayName = "IT-SEC-07b crear reservas: al pasar el límite por usuario responde 429; otro Student no se ve afectado")]
    public async Task Reservation_creation_is_rate_limited_per_user()
    {
        await using var app = await CeldApp.StartAsync(fixture, new Dictionary<string, string?> { ["RateLimiting:ReservationsPerMinute"] = "2", ["RateLimiting:WindowSeconds"] = "3600" });
        var student1 = await app.LoginAsync("student1");
        var student2 = await app.LoginAsync("student2");

        Assert.Equal(HttpStatusCode.Created, (await ReserveAsync(student1, await app.ItemIdAsync("CAM-01"))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await ReserveAsync(student1, await app.ItemIdAsync("CAM-02"))).StatusCode);
        await Asserts.ProblemAsync(await ReserveAsync(student1, await app.ItemIdAsync("CAM-03")), HttpStatusCode.TooManyRequests, Problems.RateLimited);

        // El límite es por usuario de la sesión, no global.
        Assert.Equal(HttpStatusCode.Created, (await ReserveAsync(student2, await app.ItemIdAsync("CAM-03"))).StatusCode);

        // Un 429 no deja nada a medias: CAM-03 quedó solo con la reserva de student2.
        var forCam03 = await app.WithDbAsync(async db =>
        {
            var id = await db.EquipmentItems.Where(i => i.AssetCode == "CAM-03").Select(i => i.Id).SingleAsync();
            return await db.Reservations.CountAsync(r => r.EquipmentItemId == id);
        });
        Assert.Equal(1, forCam03);
    }

    [Fact(DisplayName = "IT-SEC-08 sesión con vida máxima absoluta: vencida → 401 aunque la cookie se siga renovando")]
    public async Task Session_has_absolute_lifetime()
    {
        // Con 0 minutos toda sesión ya pasó su vida máxima en el primer request después del login.
        await using var expired = await CeldApp.StartAsync(fixture, new Dictionary<string, string?> { ["Auth:AbsoluteSessionMinutes"] = "0" });
        var student = await expired.LoginAsync("student1");
        await Asserts.ProblemAsync(await student.GetAsync("/api/reservations/mine"), HttpStatusCode.Unauthorized, Problems.Unauthenticated);

        // Con el valor por defecto (8 h) la misma sesión funciona.
        await using var normal = await CeldApp.StartAsync(fixture);
        Assert.Equal(HttpStatusCode.OK, (await (await normal.LoginAsync("student1")).GetAsync("/api/reservations/mine")).StatusCode);
    }

    [Fact(DisplayName = "IT-SEC-09 cabeceras Cross-Origin (CORP y COOP same-origin) en respuestas del API, también en errores")]
    public async Task Api_sends_cross_origin_isolation_headers()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        foreach (var path in new[] { "/api/equipment", "/api/no-existe" })
        {
            var response = await app.NewClient().GetAsync(path);
            Assert.Equal("same-origin", response.Headers.GetValues("Cross-Origin-Resource-Policy").Single());
            Assert.Equal("same-origin", response.Headers.GetValues("Cross-Origin-Opener-Policy").Single());
        }
    }

    [Fact(DisplayName = "IT-RES-12 (CR-01) sin configurar no hay límite por Student; con límite 2 la tercera es 409 y al cancelar se libera")]
    public async Task Active_reservation_limit_is_off_by_default_and_enforced_when_configured()
    {
        // Apagado (SRS v1.1.1 tal cual): un Student reserva 3 items sin problema.
        await using (var off = await CeldApp.StartAsync(fixture))
        {
            var student = await off.LoginAsync("student1");
            foreach (var code in Items.Take(3))
            {
                Assert.Equal(HttpStatusCode.Created, (await ReserveAsync(student, await off.ItemIdAsync(code))).StatusCode);
            }
        }

        await using var app = await CeldApp.StartAsync(fixture, new Dictionary<string, string?> { ["Reservations:MaxActivePerStudent"] = "2" });
        var student1 = await app.LoginAsync("student1");
        var first = await (await ReserveAsync(student1, await app.ItemIdAsync("CAM-01"))).Content.ReadFromJsonAsync<ReservationDetail>();
        Assert.Equal(HttpStatusCode.Created, (await ReserveAsync(student1, await app.ItemIdAsync("CAM-02"))).StatusCode);

        var refused = await Asserts.ProblemAsync(await ReserveAsync(student1, await app.ItemIdAsync("CAM-03")), HttpStatusCode.Conflict, Problems.Conflict);
        Assert.Contains("máximo es 2", refused.Title);
        Assert.Equal(0, await app.WithDbAsync(db => db.Reservations.CountAsync(r => r.EquipmentItem!.AssetCode == "CAM-03")));

        // Otro Student tiene su propio cupo.
        var student2 = await app.LoginAsync("student2");
        Assert.Equal(HttpStatusCode.Created, (await ReserveAsync(student2, await app.ItemIdAsync("CAM-03"))).StatusCode);

        // Cancelar libera un lugar (BR-RES-005); el estado sigue saliendo de la BD.
        Assert.Equal(HttpStatusCode.OK, (await student1.PostAsync($"/api/reservations/{first!.Id}/cancel")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await ReserveAsync(student1, await app.ItemIdAsync("LAP-01"))).StatusCode);
    }

    [Fact(DisplayName = "IT-RES-12b (CR-01) límite 1 y 6 reservas simultáneas del mismo Student en items distintos → exactamente 1 éxito")]
    public async Task Active_reservation_limit_holds_under_concurrency()
    {
        await using var app = await CeldApp.StartAsync(fixture, new Dictionary<string, string?> { ["Reservations:MaxActivePerStudent"] = "1" });
        var student = await app.LoginAsync("student1");
        var ids = new List<Guid>();
        foreach (var code in Items)
        {
            ids.Add(await app.ItemIdAsync(code));
        }

        var responses = await Task.WhenAll(ids.Select(id => Task.Run(() => ReserveAsync(student, id))));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(ids.Count - 1, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        var active = await app.WithDbAsync(db => db.Reservations.CountAsync(
            r => r.Student!.UserName == "student1" && (r.Status == ReservationStatus.Reserved || r.Status == ReservationStatus.CheckedOut)));
        Assert.Equal(1, active);
    }
}
