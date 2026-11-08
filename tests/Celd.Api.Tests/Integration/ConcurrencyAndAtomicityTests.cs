using System.Net;
using System.Net.Http.Json;
using Celd.Api.Contracts;
using Celd.Api.Data;
using Celd.Api.Domain;
using Celd.Api.Errors;
using Celd.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Celd.Api.Tests.Integration;

/// <summary>
/// Las pruebas "provider-faithful" que el prompt de Week 2 exige SIEMPRE: AC-04 y AC-10.
/// Corren contra PostgreSQL real en Testcontainers, porque el índice parcial, las transacciones
/// y xmin no existen en un proveedor falso.
/// </summary>
[Collection("postgres")]
public class ConcurrencyAndAtomicityTests(PostgresFixture fixture)
{
    // ---------------------------------------------------------------- AC-04

    [Fact(DisplayName = "IT-RES-03 (AC-04) 10 reservas simultáneas del mismo item → exactamente 1 éxito y 9 × 409")]
    public async Task Parallel_reservations_produce_one_winner()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var itemId = await app.ItemIdAsync("CAM-03");
        var student1 = await app.LoginAsync("student1");
        var student2 = await app.LoginAsync("student2");

        using var start = new ManualResetEventSlim(false);
        var tasks = Enumerable.Range(0, 10).Select(i => Task.Run(async () =>
        {
            start.Wait();
            return await (i % 2 == 0 ? student1 : student2).ReserveAsync(itemId);
        })).ToArray();
        start.Set();
        var responses = await Task.WhenAll(tasks);

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(9, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        foreach (var loser in responses.Where(r => r.StatusCode == HttpStatusCode.Conflict))
        {
            await Asserts.ProblemAsync(loser, HttpStatusCode.Conflict, Problems.Conflict);
        }

        var (active, created) = await app.WithDbAsync(async db =>
            (await db.Reservations.CountAsync(r => r.EquipmentItemId == itemId
                                                   && (r.Status == ReservationStatus.Reserved || r.Status == ReservationStatus.CheckedOut)),
             await db.ReservationHistoryEvents.CountAsync(e => e.Reservation!.EquipmentItemId == itemId && e.EventType == "Created")));
        Assert.Equal(1, active);
        Assert.Equal(1, created);
    }

    [Fact(DisplayName = "IT-RES-03b (AC-04) el índice único parcial rechaza una 2ª reserva activa aunque se salte el controller")]
    public async Task Database_index_is_the_real_guarantee()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var itemId = await app.ItemIdAsync("CAM-03");
        var studentId = await app.WithDbAsync(db => db.Users.Where(u => u.UserName == "student1").Select(u => u.Id).SingleAsync());

        Reservation NewRow(ReservationStatus status) => new()
        {
            Id = Guid.NewGuid(),
            EquipmentItemId = itemId,
            StudentId = studentId,
            Status = status,
            CreatedAtUtc = DateTime.UtcNow,
        };

        // Cancelled y Returned no cuentan para el índice parcial.
        await app.WithDbAsync(async db =>
        {
            db.Reservations.AddRange(NewRow(ReservationStatus.Cancelled), NewRow(ReservationStatus.Returned), NewRow(ReservationStatus.Reserved));
            return await db.SaveChangesAsync();
        });

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => app.WithDbAsync(async db =>
        {
            db.Reservations.Add(NewRow(ReservationStatus.CheckedOut));
            return await db.SaveChangesAsync();
        }));
        var pg = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, pg.SqlState);
        Assert.Equal(CeldDbContext.ActiveReservationIndex, pg.ConstraintName);
    }

    // ---------------------------------------------------------------- AC-10

    [Fact(DisplayName = "IT-RES-09 (AC-10) falla forzada al guardar → ni el estado ni el evento quedan guardados")]
    public async Task Forced_persistence_failure_leaves_no_partial_state()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var student = await app.LoginAsync("student1");
        var staff = await app.LoginAsync("staff1");

        // Caso A: pickup. El UPDATE del estado sí llega a ejecutarse; el INSERT del evento falla
        // por un CHECK agregado solo para la prueba. Toda la transacción debe deshacerse.
        var r = await student.ReserveOkAsync(await app.ItemIdAsync("LAP-02"));
        await app.ExecuteSqlAsync(
            "ALTER TABLE celd.\"ReservationHistoryEvents\" ADD CONSTRAINT test_force_fail_pickup CHECK (\"EventType\" <> 'PickedUp') NOT VALID");

        var failed = await staff.PostAsync($"/api/staff/reservations/{r.Id}/pickup");
        await Asserts.ProblemAsync(failed, HttpStatusCode.InternalServerError, Problems.ServerError);

        var (status, events) = await app.WithDbAsync(async db =>
            (await db.Reservations.Where(x => x.Id == r.Id).Select(x => x.Status).SingleAsync(),
             await db.ReservationHistoryEvents.Where(e => e.ReservationId == r.Id).Select(e => e.EventType).ToListAsync()));
        Assert.Equal(ReservationStatus.Reserved, status);
        Assert.Equal(new[] { "Created" }, events);

        // Al quitar la falla, la misma acción funciona: no quedó nada "a medias" que la bloquee.
        await app.ExecuteSqlAsync("ALTER TABLE celd.\"ReservationHistoryEvents\" DROP CONSTRAINT test_force_fail_pickup");
        Assert.Equal(HttpStatusCode.OK, (await staff.PostAsync($"/api/staff/reservations/{r.Id}/pickup")).StatusCode);

        // Caso B: crear. Si el evento Created no se puede guardar, tampoco queda la reserva.
        var itemId = await app.ItemIdAsync("PRJ-01");
        await app.ExecuteSqlAsync(
            "ALTER TABLE celd.\"ReservationHistoryEvents\" ADD CONSTRAINT test_force_fail_create CHECK (\"EventType\" <> 'Created') NOT VALID");

        await Asserts.ProblemAsync(await student.ReserveAsync(itemId), HttpStatusCode.InternalServerError, Problems.ServerError);
        Assert.Equal(0, await app.WithDbAsync(db => db.Reservations.CountAsync(x => x.EquipmentItemId == itemId)));
        var item = await student.Http.GetFromJsonAsync<EquipmentDetail>($"/api/equipment/{itemId}");
        Assert.True(item!.Available);
    }

    [Fact(DisplayName = "IT-RES-10 (AC-10) cada creación y transición aceptada tiene su evento con actor y hora UTC, en orden")]
    public async Task Every_accepted_change_has_one_history_event()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var student = await app.LoginAsync("student1");
        var staff = await app.LoginAsync("staff1");
        var before = DateTime.UtcNow.AddSeconds(-5);

        var lent = await student.ReserveOkAsync(await app.ItemIdAsync("CAM-01"));
        await staff.PostAsync($"/api/staff/reservations/{lent.Id}/pickup");
        var final = (await (await staff.PostAsync($"/api/staff/reservations/{lent.Id}/return")).Content.ReadFromJsonAsync<ReservationDetail>())!;

        Assert.Equal(new[] { "Created", "PickedUp", "Returned" }, final.History.Select(h => h.EventType));
        Assert.Equal(new[] { "Reserved", "CheckedOut", "Returned" }, final.History.Select(h => h.ResultingStatus));
        Assert.Equal(new[] { "Student One", "Desk Staff", "Desk Staff" }, final.History.Select(h => h.ActorDisplayName));
        Assert.All(final.History, h => Assert.InRange(h.OccurredAtUtc.ToUniversalTime(), before, DateTime.UtcNow.AddSeconds(5)));
        Assert.True(final.History.Zip(final.History.Skip(1)).All(p => p.First.OccurredAtUtc <= p.Second.OccurredAtUtc));

        var cancelled = await student.ReserveOkAsync(await app.ItemIdAsync("CAM-02"));
        var afterCancel = (await (await student.PostAsync($"/api/reservations/{cancelled.Id}/cancel")).Content.ReadFromJsonAsync<ReservationDetail>())!;
        Assert.Equal(new[] { "Created", "Cancelled" }, afterCancel.History.Select(h => h.EventType));

        // Staff ve el mismo historial (FR-RES-007).
        var staffView = await staff.Http.GetFromJsonAsync<ReservationDetail>($"/api/staff/reservations/{lent.Id}");
        Assert.Equal(3, staffView!.History.Count);

        // En la BD: 5 operaciones aceptadas = 5 eventos, cada uno con actor y hora en UTC.
        var rows = await app.WithDbAsync(db => db.ReservationHistoryEvents.ToListAsync());
        Assert.Equal(5, rows.Count);
        Assert.All(rows, e =>
        {
            Assert.NotEqual(Guid.Empty, e.ActorUserId);
            Assert.Equal(DateTimeKind.Utc, e.OccurredAtUtc.Kind);
        });
    }
}
