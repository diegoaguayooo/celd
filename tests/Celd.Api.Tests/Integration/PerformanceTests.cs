using System.Diagnostics;
using System.Net;
using Celd.Api.Data;
using Celd.Api.Domain;
using Celd.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Xunit.Abstractions;

namespace Celd.Api.Tests.Integration;

/// <summary>
/// PERF-01 (NFR-PERF-001, AC-16): con ≥50 Items y 100 Reservations históricas, una petición normal de
/// catálogo o de lista de reservas termina en menos de 2 s después del calentamiento.
/// Corre contra PostgreSQL real (Testcontainers). Los tiempos medidos salen en la salida de la prueba
/// (consola de CI y archivo .trx del run), así quedan como evidencia por SHA. El script
/// scripts/perf-check.sh mide lo mismo por HTTP real contra la app corriendo en local.
/// </summary>
[Collection("postgres")]
public class PerformanceTests(PostgresFixture fixture, ITestOutputHelper output)
{
    private const int TargetItems = 50;
    private const int HistoricalReservations = 100;
    private const int Samples = 20;
    private static readonly TimeSpan Bound = TimeSpan.FromSeconds(2);

    [Fact(DisplayName = "PERF-01 50 items / 100 reservas históricas: catálogo y listas de reservas < 2 s")]
    public async Task Lists_stay_under_two_seconds()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        await SeedPerformanceDataAsync(app);

        var (items, reservations, events) = await app.WithDbAsync(async db =>
            (await db.EquipmentItems.CountAsync(), await db.Reservations.CountAsync(), await db.ReservationHistoryEvents.CountAsync()));
        output.WriteLine($"PERF-01 datos: {items} items, {reservations} reservas, {events} eventos de historial");
        Assert.True(items >= TargetItems);
        Assert.True(reservations >= HistoricalReservations);

        var visitor = app.NewClient();
        var student = await app.LoginAsync("student1");
        var staff = await app.LoginAsync("staff1");
        var endpoints = new (string Name, ApiClient Client, string Path)[]
        {
            ("catálogo (visitante)", visitor, "/api/equipment"),
            ("catálogo con búsqueda", visitor, "/api/equipment?search=item&category=Camera"),
            ("Mis reservas (student1)", student, "/api/reservations/mine"),
            ("cola de Staff (todas)", staff, "/api/staff/reservations"),
            ("cola de Staff (Returned)", staff, "/api/staff/reservations?status=Returned"),
        };

        foreach (var (name, client, path) in endpoints)
        {
            for (var i = 0; i < 3; i++)
            {
                (await client.GetAsync(path)).EnsureSuccessStatusCode();   // calentamiento
            }

            var times = new List<double>();
            for (var i = 0; i < Samples; i++)
            {
                var sw = Stopwatch.StartNew();
                var response = await client.GetAsync(path);
                await response.Content.ReadAsByteArrayAsync();
                sw.Stop();
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                times.Add(sw.Elapsed.TotalMilliseconds);
            }

            times.Sort();
            var p50 = times[times.Count / 2];
            var p95 = times[(int)Math.Ceiling(times.Count * 0.95) - 1];
            var max = times[^1];
            output.WriteLine($"PERF-01 {name,-26} {path,-45} n={Samples} p50={p50,7:F1} ms  p95={p95,7:F1} ms  max={max,7:F1} ms  límite={Bound.TotalMilliseconds} ms");
            Assert.True(max < Bound.TotalMilliseconds, $"{name}: {max:F1} ms supera el límite de {Bound.TotalMilliseconds} ms");
        }
    }

    /// <summary>Completa hasta 50 items y crea 100 reservas terminadas (Returned/Cancelled) con su historial.</summary>
    private static Task SeedPerformanceDataAsync(CeldApp app) => app.WithDbAsync(async db =>
    {
        var categories = new[] { "Camera", "Laptop", "Projector", "Audio", "Accessory" };
        var existing = await db.EquipmentItems.CountAsync();
        for (var i = existing + 1; i <= TargetItems; i++)
        {
            db.EquipmentItems.Add(new EquipmentItem
            {
                Id = Guid.NewGuid(),
                AssetCode = $"PERF-{i:D3}",
                Name = $"Perf item {i:D3}",
                Category = categories[i % categories.Length],
                Description = "Item de la prueba de rendimiento PERF-01.",
            });
        }

        await db.SaveChangesAsync();

        var itemIds = await db.EquipmentItems.Select(x => x.Id).ToListAsync();
        var students = await db.Users.Where(u => u.Role == Roles.Student).Select(u => u.Id).ToListAsync();
        var staffId = await db.Users.Where(u => u.Role == Roles.Staff).Select(u => u.Id).SingleAsync();
        var start = DateTime.UtcNow.AddDays(-60);

        for (var n = 0; n < HistoricalReservations; n++)
        {
            var created = start.AddHours(n * 12);
            var reservation = new Reservation
            {
                Id = Guid.NewGuid(),
                EquipmentItemId = itemIds[n % itemIds.Count],
                StudentId = students[n % students.Count],
                Status = ReservationStatus.Reserved,
                CreatedAtUtc = created,
            };
            reservation.History.Add(ReservationTransitions.CreatedEvent(reservation, reservation.StudentId, created));

            // Dos de cada tres terminan devueltas (3 eventos); el resto, canceladas (2 eventos).
            var steps = n % 3 == 2
                ? new[] { (ReservationAction.Cancel, Roles.Student, reservation.StudentId) }
                : new[] { (ReservationAction.Pickup, Roles.Staff, staffId), (ReservationAction.Return, Roles.Staff, staffId) };
            var at = created;
            foreach (var (action, role, actor) in steps)
            {
                at = at.AddHours(2);
                reservation.History.Add(ReservationTransitions.Apply(reservation, action, role, actor, at)!);
            }

            db.Reservations.Add(reservation);
        }

        await db.SaveChangesAsync();
        return true;
    });
}
