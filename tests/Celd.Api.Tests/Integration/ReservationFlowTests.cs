using System.Net;
using System.Net.Http.Json;
using Celd.Api.Contracts;
using Celd.Api.Domain;
using Celd.Api.Errors;
using Celd.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Celd.Api.Tests.Integration;

[Collection("postgres")]
public class ReservationFlowTests(PostgresFixture fixture)
{
    private static async Task<ReservationDetail> ReadAsync(HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<ReservationDetail>())!;

    private static async Task<bool> AvailableAsync(ApiClient c, Guid itemId) =>
        (await c.Http.GetFromJsonAsync<EquipmentDetail>($"/api/equipment/{itemId}"))!.Available;

    [Fact(DisplayName = "IT-RES-01 reservar item disponible → 201 Reserved + evento Created; aparece en Mis reservas")]
    public async Task Reserve_available_item()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var itemId = await app.ItemIdAsync("CAM-02");
        var student = await app.LoginAsync("student1");

        var response = await student.ReserveAsync(itemId);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await ReadAsync(response);
        Assert.Equal("Reserved", created.Status);
        Assert.True(created.IsActive);
        Assert.Equal("Student One", created.StudentDisplayName);
        var evt = Assert.Single(created.History);
        Assert.Equal("Created", evt.EventType);
        Assert.Equal("Reserved", evt.ResultingStatus);

        var mine = await student.Http.GetFromJsonAsync<List<ReservationSummary>>("/api/reservations/mine");
        Assert.Equal(created.Id, Assert.Single(mine!).Id);
        Assert.False(await AvailableAsync(student, itemId));
    }

    [Fact(DisplayName = "IT-RES-02 item no disponible → 409; Staff → 403; anónimo → 401; item inexistente → 404; body inválido → 400")]
    public async Task Reserve_negative_paths()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var itemId = await app.ItemIdAsync("CAM-02");
        var student1 = await app.LoginAsync("student1");
        var student2 = await app.LoginAsync("student2");
        var staff = await app.LoginAsync("staff1");

        await student1.ReserveOkAsync(itemId);

        await Asserts.ProblemAsync(await student2.ReserveAsync(itemId), HttpStatusCode.Conflict, Problems.Conflict);
        await Asserts.ProblemAsync(await staff.ReserveAsync(await app.ItemIdAsync("CAM-03")), HttpStatusCode.Forbidden, Problems.Forbidden);
        await Asserts.ProblemAsync(await app.NewClient().ReserveAsync(await app.ItemIdAsync("CAM-03")), HttpStatusCode.Unauthorized, Problems.Unauthenticated);
        await Asserts.ProblemAsync(await student2.ReserveAsync(Guid.NewGuid()), HttpStatusCode.NotFound, Problems.NotFound);
        await Asserts.ProblemAsync(await student2.PostAsync("/api/reservations", new { }), HttpStatusCode.BadRequest, Problems.Validation);

        Assert.Equal(1, await app.WithDbAsync(db => db.Reservations.CountAsync()));
        Assert.Equal(1, await app.WithDbAsync(db => db.ReservationHistoryEvents.CountAsync()));
    }

    [Fact(DisplayName = "IT-RES-04 Student B no puede ver ni cancelar la reserva de Student A (404, BR-AUT-002)")]
    public async Task Other_students_reservation_is_hidden()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var student1 = await app.LoginAsync("student1");
        var student2 = await app.LoginAsync("student2");
        var reservation = await student1.ReserveOkAsync(await app.ItemIdAsync("LAP-01"));

        await Asserts.ProblemAsync(await student2.GetAsync($"/api/reservations/{reservation.Id}"), HttpStatusCode.NotFound, Problems.NotFound);
        await Asserts.ProblemAsync(await student2.PostAsync($"/api/reservations/{reservation.Id}/cancel"), HttpStatusCode.NotFound, Problems.NotFound);
        Assert.Empty((await student2.Http.GetFromJsonAsync<List<ReservationSummary>>("/api/reservations/mine"))!);

        var status = await app.WithDbAsync(db => db.Reservations.Where(r => r.Id == reservation.Id).Select(r => r.Status).SingleAsync());
        Assert.Equal(ReservationStatus.Reserved, status);
        Assert.Equal(1, await app.WithDbAsync(db => db.ReservationHistoryEvents.CountAsync(e => e.ReservationId == reservation.Id)));
    }

    [Fact(DisplayName = "IT-RES-05 cancelar la propia → Cancelled, item Available, historial conservado")]
    public async Task Cancel_own_reservation()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var itemId = await app.ItemIdAsync("LAP-01");
        var student = await app.LoginAsync("student1");
        var reservation = await student.ReserveOkAsync(itemId);

        var response = await student.PostAsync($"/api/reservations/{reservation.Id}/cancel");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cancelled = await ReadAsync(response);
        Assert.Equal("Cancelled", cancelled.Status);
        Assert.False(cancelled.IsActive);
        Assert.Equal(new[] { "Created", "Cancelled" }, cancelled.History.Select(h => h.EventType));
        Assert.True(await AvailableAsync(student, itemId));

        var mine = await student.Http.GetFromJsonAsync<List<ReservationSummary>>("/api/reservations/mine");
        Assert.False(Assert.Single(mine!).IsActive);   // sigue en el historial (BR-RES-005, BR-RES-008)
    }

    [Fact(DisplayName = "IT-RES-06 Student y Visitor no pueden hacer pickup/return ni ver la cola (403/401)")]
    public async Task Only_staff_records_pickup_and_return()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var student = await app.LoginAsync("student1");
        var reservation = await student.ReserveOkAsync(await app.ItemIdAsync("MIC-01"));
        var visitor = app.NewClient();

        await Asserts.ProblemAsync(await student.PostAsync($"/api/staff/reservations/{reservation.Id}/pickup"), HttpStatusCode.Forbidden, Problems.Forbidden);
        await Asserts.ProblemAsync(await student.PostAsync($"/api/staff/reservations/{reservation.Id}/return"), HttpStatusCode.Forbidden, Problems.Forbidden);
        await Asserts.ProblemAsync(await student.GetAsync("/api/staff/reservations"), HttpStatusCode.Forbidden, Problems.Forbidden);
        await Asserts.ProblemAsync(await visitor.PostAsync($"/api/staff/reservations/{reservation.Id}/pickup"), HttpStatusCode.Unauthorized, Problems.Unauthenticated);
        await Asserts.ProblemAsync(await visitor.GetAsync("/api/staff/reservations"), HttpStatusCode.Unauthorized, Problems.Unauthenticated);

        var status = await app.WithDbAsync(db => db.Reservations.Where(r => r.Id == reservation.Id).Select(r => r.Status).SingleAsync());
        Assert.Equal(ReservationStatus.Reserved, status);
    }

    [Fact(DisplayName = "IT-RES-07 Staff: cola con filtro, pickup → CheckedOut, return → Returned, el item se puede reservar de nuevo")]
    public async Task Staff_pickup_and_return_then_rereserve()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var itemId = await app.ItemIdAsync("TRI-01");
        var student1 = await app.LoginAsync("student1");
        var student2 = await app.LoginAsync("student2");
        var staff = await app.LoginAsync("staff1");
        var reservation = await student1.ReserveOkAsync(itemId);

        var queue = await staff.Http.GetFromJsonAsync<List<ReservationSummary>>("/api/staff/reservations?status=Reserved");
        var row = Assert.Single(queue!);
        Assert.Equal("Student One", row.StudentDisplayName);
        Assert.Empty((await staff.Http.GetFromJsonAsync<List<ReservationSummary>>("/api/staff/reservations?status=Returned"))!);

        var pickup = await staff.PostAsync($"/api/staff/reservations/{reservation.Id}/pickup");
        Assert.Equal(HttpStatusCode.OK, pickup.StatusCode);
        Assert.Equal("CheckedOut", (await ReadAsync(pickup)).Status);
        Assert.False(await AvailableAsync(staff, itemId));

        var ret = await staff.PostAsync($"/api/staff/reservations/{reservation.Id}/return");
        Assert.Equal(HttpStatusCode.OK, ret.StatusCode);
        Assert.Equal("Returned", (await ReadAsync(ret)).Status);
        Assert.True(await AvailableAsync(staff, itemId));

        // BR-RES-005: el índice parcial ignora Returned, así que otro Student puede reservar.
        var again = await student2.ReserveOkAsync(itemId);
        Assert.NotEqual(reservation.Id, again.Id);
    }

    [Fact(DisplayName = "IT-RES-08 transiciones ilegales, repetidas y obsoletas → 409 sin evento nuevo")]
    public async Task Illegal_repeated_and_stale_transitions()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var student = await app.LoginAsync("student1");
        var staff = await app.LoginAsync("staff1");

        async Task<int> EventsAsync(Guid id) => await app.WithDbAsync(db => db.ReservationHistoryEvents.CountAsync(e => e.ReservationId == id));

        // Return sobre Reserved (no se puede saltar el pickup).
        var r1 = await student.ReserveOkAsync(await app.ItemIdAsync("CAM-01"));
        await Asserts.ProblemAsync(await staff.PostAsync($"/api/staff/reservations/{r1.Id}/return"), HttpStatusCode.Conflict, Problems.Conflict);
        Assert.Equal(1, await EventsAsync(r1.Id));

        // Cancelar después del pickup (pantalla vieja del Student).
        Assert.Equal(HttpStatusCode.OK, (await staff.PostAsync($"/api/staff/reservations/{r1.Id}/pickup")).StatusCode);
        await Asserts.ProblemAsync(await student.PostAsync($"/api/reservations/{r1.Id}/cancel"), HttpStatusCode.Conflict, Problems.Conflict);
        Assert.Equal(2, await EventsAsync(r1.Id));

        // Return repetido: el segundo no crea un segundo evento.
        Assert.Equal(HttpStatusCode.OK, (await staff.PostAsync($"/api/staff/reservations/{r1.Id}/return")).StatusCode);
        await Asserts.ProblemAsync(await staff.PostAsync($"/api/staff/reservations/{r1.Id}/return"), HttpStatusCode.Conflict, Problems.Conflict);
        Assert.Equal(3, await EventsAsync(r1.Id));

        // Pickup sobre una reserva ya cancelada (pantalla vieja de Staff).
        var r2 = await student.ReserveOkAsync(await app.ItemIdAsync("CAM-02"));
        Assert.Equal(HttpStatusCode.OK, (await student.PostAsync($"/api/reservations/{r2.Id}/cancel")).StatusCode);
        await Asserts.ProblemAsync(await staff.PostAsync($"/api/staff/reservations/{r2.Id}/pickup"), HttpStatusCode.Conflict, Problems.Conflict);
        await Asserts.ProblemAsync(await student.PostAsync($"/api/reservations/{r2.Id}/cancel"), HttpStatusCode.Conflict, Problems.Conflict);
        Assert.Equal(2, await EventsAsync(r2.Id));
    }

    [Fact(DisplayName = "IT-RES-08b carrera real: cancel del Student y pickup de Staff a la vez → exactamente uno gana")]
    public async Task Concurrent_cancel_and_pickup_one_wins()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var student = await app.LoginAsync("student1");
        var staff = await app.LoginAsync("staff1");

        // Se repite varias veces para aumentar la probabilidad de que las dos peticiones se crucen de verdad.
        foreach (var asset in new[] { "CAM-01", "CAM-02", "CAM-03", "LAP-01", "LAP-02" })
        {
            var r = await student.ReserveOkAsync(await app.ItemIdAsync(asset));
            var results = await Task.WhenAll(
                Task.Run(() => student.PostAsync($"/api/reservations/{r.Id}/cancel")),
                Task.Run(() => staff.PostAsync($"/api/staff/reservations/{r.Id}/pickup")));

            Assert.Equal(1, results.Count(x => x.StatusCode == HttpStatusCode.OK));
            Assert.Equal(1, results.Count(x => x.StatusCode == HttpStatusCode.Conflict));

            var (status, events) = await app.WithDbAsync(async db =>
                (await db.Reservations.Where(x => x.Id == r.Id).Select(x => x.Status).SingleAsync(),
                 await db.ReservationHistoryEvents.CountAsync(e => e.ReservationId == r.Id)));
            Assert.Contains(status, new[] { ReservationStatus.Cancelled, ReservationStatus.CheckedOut });
            Assert.Equal(2, events);   // Created + el ganador; el perdedor no deja evento
        }
    }

    [Fact(DisplayName = "IT-RES-11 no existe DELETE de reservas (BR-RES-008)")]
    public async Task No_delete_endpoint()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var student = await app.LoginAsync("student1");
        var staff = await app.LoginAsync("staff1");
        var r = await student.ReserveOkAsync(await app.ItemIdAsync("CAM-01"));

        foreach (var (client, path) in new[] { (student, $"/api/reservations/{r.Id}"), (staff, $"/api/staff/reservations/{r.Id}") })
        {
            var response = await client.Http.DeleteAsync(path);
            Assert.Contains(response.StatusCode, new[] { HttpStatusCode.MethodNotAllowed, HttpStatusCode.NotFound });
        }

        Assert.Equal(1, await app.WithDbAsync(db => db.Reservations.CountAsync()));
        Assert.Equal(1, await app.WithDbAsync(db => db.ReservationHistoryEvents.CountAsync()));
    }
}
