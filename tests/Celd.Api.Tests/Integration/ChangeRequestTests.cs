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
/// CR-02 (plazo de recogida y fecha de devolución, ADR-007). Apagado por defecto: con su valor por defecto el
/// comportamiento es el del SRS v1.1.1. Contra PostgreSQL real: el vencimiento usa el índice único parcial y xmin.
/// </summary>
[Collection("postgres")]
public class ChangeRequestTests(PostgresFixture fixture)
{
    private static readonly Dictionary<string, string?> Cr02On = new()
    {
        ["Reservations:PickupWindowHours"] = "48",
        ["Reservations:LoanDays"] = "7",
    };

    private static async Task<ReservationDetail> ReserveAsync(CeldApp app, ApiClient student, string assetCode)
    {
        var response = await student.PostAsync("/api/reservations", new { equipmentItemId = await app.ItemIdAsync(assetCode) });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ReservationDetail>())!;
    }

    [Fact(DisplayName = "IT-RES-13 (CR-02) apagado por defecto: sin plazo, nada vence y no existe el usuario técnico")]
    public async Task Pickup_window_is_off_by_default()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var student = await app.LoginAsync("student1");
        var reservation = await ReserveAsync(app, student, "CAM-01");
        Assert.Null(reservation.PickupDeadlineUtc);

        // Aunque la reserva tenga 10 días, sigue Reserved: el SRS v1.1.1 no tiene vencimiento.
        await app.ExecuteSqlAsync($"UPDATE celd.\"Reservations\" SET \"CreatedAtUtc\" = now() - interval '10 days' WHERE \"Id\" = '{reservation.Id}'");
        var again = await student.Http.GetFromJsonAsync<ReservationDetail>($"/api/reservations/{reservation.Id}");
        Assert.Equal("Reserved", again!.Status);
        Assert.Equal(0, await app.WithDbAsync(db => db.Users.CountAsync(u => u.UserName == ReservationPolicies.SystemUserName)));
    }

    [Fact(DisplayName = "IT-RES-14 (CR-02) una reserva no recogida a tiempo vence: Cancelled con evento Expired del sistema, el item se libera y no se puede entregar")]
    public async Task Reservation_not_picked_up_in_time_expires()
    {
        await using var app = await CeldApp.StartAsync(fixture, Cr02On);
        var owner = await app.LoginAsync("student1");
        var other = await app.LoginAsync("student2");
        var staff = await app.LoginAsync("staff1");

        var reservation = await ReserveAsync(app, owner, "CAM-01");
        Assert.NotNull(reservation.PickupDeadlineUtc);
        Assert.InRange((reservation.PickupDeadlineUtc!.Value - reservation.CreatedAtUtc).TotalHours, 47.9, 48.1);

        // Dentro del plazo, el item sigue ocupado.
        Assert.False((await other.Http.GetFromJsonAsync<EquipmentDetail>($"/api/equipment/{reservation.EquipmentItemId}"))!.Available);

        // Pasa el plazo.
        await app.ExecuteSqlAsync($"UPDATE celd.\"Reservations\" SET \"PickupDeadlineUtc\" = now() - interval '1 minute' WHERE \"Id\" = '{reservation.Id}'");

        // Cualquier consulta aplica el vencimiento: el item vuelve a estar disponible y otro Student lo puede reservar.
        Assert.True((await other.Http.GetFromJsonAsync<EquipmentDetail>($"/api/equipment/{reservation.EquipmentItemId}"))!.Available);
        await ReserveAsync(app, other, "CAM-01");

        // La reserva vencida quedó Cancelled, con su History Event del sistema (BR-RES-004, DR-004).
        var expired = await owner.Http.GetFromJsonAsync<ReservationDetail>($"/api/reservations/{reservation.Id}");
        Assert.Equal("Cancelled", expired!.Status);
        Assert.False(expired.IsActive);
        var last = expired.History.Last();
        Assert.Equal(("Expired", "Cancelled", "Sistema (vencimiento automático)"), (last.EventType, last.ResultingStatus, last.ActorDisplayName));
        Assert.Equal(2, expired.History.Count);

        // Staff ya no puede entregarla (BR-RES-003).
        await Asserts.ProblemAsync(await staff.PostAsync($"/api/staff/reservations/{reservation.Id}/pickup"), HttpStatusCode.Conflict, Problems.Conflict);
    }

    [Fact(DisplayName = "IT-RES-15 (CR-02) el pickup fija la fecha de devolución; pasada la fecha el préstamo sale Atrasado; al devolverlo deja de estarlo")]
    public async Task Pickup_sets_due_date_and_late_loans_are_marked_overdue()
    {
        await using var app = await CeldApp.StartAsync(fixture, Cr02On);
        var student = await app.LoginAsync("student1");
        var staff = await app.LoginAsync("staff1");
        var reservation = await ReserveAsync(app, student, "LAP-01");

        var pickup = await staff.PostAsync($"/api/staff/reservations/{reservation.Id}/pickup");
        Assert.Equal(HttpStatusCode.OK, pickup.StatusCode);
        var checkedOut = (await pickup.Content.ReadFromJsonAsync<ReservationDetail>())!;
        Assert.NotNull(checkedOut.DueAtUtc);
        Assert.InRange((checkedOut.DueAtUtc!.Value - DateTime.UtcNow).TotalDays, 6.9, 7.1);
        Assert.False(checkedOut.IsOverdue);

        await app.ExecuteSqlAsync($"UPDATE celd.\"Reservations\" SET \"DueAtUtc\" = now() - interval '1 hour' WHERE \"Id\" = '{reservation.Id}'");

        // "Atrasado" es un dato calculado: el estado sigue CheckedOut y lo ven Staff y el Student.
        var queue = await staff.Http.GetFromJsonAsync<List<ReservationSummary>>("/api/staff/reservations?status=CheckedOut");
        var late = Assert.Single(queue!, r => r.Id == reservation.Id);
        Assert.Equal(("CheckedOut", true), (late.Status, late.IsOverdue));
        var mine = await student.Http.GetFromJsonAsync<List<ReservationSummary>>("/api/reservations/mine");
        Assert.True(Assert.Single(mine!, r => r.Id == reservation.Id).IsOverdue);

        var returned = (await (await staff.PostAsync($"/api/staff/reservations/{reservation.Id}/return")).Content.ReadFromJsonAsync<ReservationDetail>())!;
        Assert.Equal(("Returned", false), (returned.Status, returned.IsOverdue));
    }

    [Fact(DisplayName = "IT-RES-16 (CR-02) el usuario técnico del sistema existe con la regla encendida y no puede iniciar sesión")]
    public async Task System_user_cannot_sign_in()
    {
        await using var app = await CeldApp.StartAsync(fixture, Cr02On);
        var role = await app.WithDbAsync(db => db.Users.Where(u => u.UserName == ReservationPolicies.SystemUserName).Select(u => u.Role).SingleAsync());
        Assert.Equal(Roles.System, role);

        await Asserts.ProblemAsync(await app.NewClient().LoginAsync(ReservationPolicies.SystemUserName, "cualquier-cosa-123"),
            HttpStatusCode.Unauthorized, Problems.Unauthenticated);
    }
}
