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
public class ErrorsAndDataTests(PostgresFixture fixture)
{
    [Fact(DisplayName = "IT-ERR-01 400/401/403/404/409 comparten forma ProblemDetails, con type distinto y sin detalles internos")]
    public async Task Problem_details_shape()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var student = await app.LoginAsync("student1");
        var staff = await app.LoginAsync("staff1");
        var r = await student.ReserveOkAsync(await app.ItemIdAsync("CAM-01"));

        var cases = new (HttpResponseMessage Response, HttpStatusCode Status, string Type)[]
        {
            (await staff.GetAsync("/api/staff/reservations?status=Lost"), HttpStatusCode.BadRequest, Problems.Validation),
            (await app.NewClient().GetAsync("/api/reservations/mine"), HttpStatusCode.Unauthorized, Problems.Unauthenticated),
            (await student.GetAsync("/api/staff/reservations"), HttpStatusCode.Forbidden, Problems.Forbidden),
            (await student.GetAsync($"/api/reservations/{Guid.NewGuid()}"), HttpStatusCode.NotFound, Problems.NotFound),
            (await staff.PostAsync($"/api/staff/reservations/{r.Id}/return"), HttpStatusCode.Conflict, Problems.Conflict),
        };

        foreach (var c in cases)
        {
            await Asserts.ProblemAsync(c.Response, c.Status, c.Type);
            var raw = await c.Response.Content.ReadAsStringAsync();
            Assert.DoesNotContain("Exception", raw);
            Assert.DoesNotContain("   at ", raw);
        }
    }

    [Fact(DisplayName = "IT-DATA-01 seed: ≥6 items con asset code único, 2 Students, 1 Staff, contraseñas solo como hash")]
    public async Task Seed_data()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var (items, codes, users) = await app.WithDbAsync(async db =>
            (await db.EquipmentItems.CountAsync(),
             await db.EquipmentItems.Select(i => i.AssetCode).Distinct().CountAsync(),
             await db.Users.ToListAsync()));

        Assert.True(items >= 6);
        Assert.Equal(items, codes);
        Assert.Equal(2, users.Count(u => u.Role == Roles.Student));
        Assert.Equal(1, users.Count(u => u.Role == Roles.Staff));
        var plain = new[] { TestPasswords.Student1, TestPasswords.Student2, TestPasswords.Staff };
        Assert.All(users, u =>
        {
            Assert.DoesNotContain(u.PasswordHash, plain);
            Assert.DoesNotContain(plain, p => u.PasswordHash.Contains(p));
            Assert.True(u.PasswordHash.Length > 40);
        });
    }

    [Fact(DisplayName = "IT-DATA-02 los datos sobreviven un reinicio del API y el seed no se duplica (DR-005, NFR-REL-002)")]
    public async Task Data_survives_restart()
    {
        Guid reservationId;
        int itemCount;
        string connectionString;

        await using (var first = await CeldApp.StartAsync(fixture))
        {
            connectionString = first.ConnectionString;
            var student = await first.LoginAsync("student1");
            var r = await student.ReserveOkAsync(await first.ItemIdAsync("MIC-01"));
            await student.PostAsync($"/api/reservations/{r.Id}/cancel");
            reservationId = r.Id;
            itemCount = await first.WithDbAsync(db => db.EquipmentItems.CountAsync());
        }

        await using var second = CeldApp.Restart(connectionString);
        var again = await second.LoginAsync("student1");
        var detail = await again.Http.GetFromJsonAsync<ReservationDetail>($"/api/reservations/{reservationId}");
        Assert.Equal("Cancelled", detail!.Status);
        Assert.Equal(2, detail.History.Count);
        Assert.Equal(itemCount, await second.WithDbAsync(db => db.EquipmentItems.CountAsync()));
        Assert.Equal(3, await second.WithDbAsync(db => db.Users.CountAsync()));
    }
}
