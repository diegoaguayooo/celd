using System.Net;
using System.Net.Http.Json;
using Celd.Api.Contracts;
using Celd.Api.Errors;
using Celd.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Celd.Api.Tests.Integration;

[Collection("postgres")]
public class AuthTests(PostgresFixture fixture)
{
    [Fact(DisplayName = "IT-AUT-01 login válido de Student y Staff; credenciales inválidas → 401 genérico")]
    public async Task Login_valid_and_invalid()
    {
        await using var app = await CeldApp.StartAsync(fixture);

        var student = app.NewClient();
        var ok = await student.LoginAsync("student1", TestPasswords.Student1);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal("Student", (await ok.Content.ReadFromJsonAsync<MeResponse>())!.Role);

        var staff = app.NewClient();
        var okStaff = await staff.LoginAsync("staff1", TestPasswords.Staff);
        Assert.Equal("Staff", (await okStaff.Content.ReadFromJsonAsync<MeResponse>())!.Role);

        // Contraseña incorrecta y usuario inexistente dan el MISMO mensaje (no revela cuál falló).
        var badPassword = await app.NewClient().LoginAsync("student1", "wrong-password");
        var unknownUser = await app.NewClient().LoginAsync("nobody", "wrong-password");
        var p1 = await Asserts.ProblemAsync(badPassword, HttpStatusCode.Unauthorized, Problems.Unauthenticated);
        var p2 = await Asserts.ProblemAsync(unknownUser, HttpStatusCode.Unauthorized, Problems.Unauthenticated);
        Assert.Equal(p1.Title, p2.Title);
    }

    [Fact(DisplayName = "IT-AUT-02 después del logout, ni la misma sesión ni una COPIA de la cookie sirven (FR-AUT-002)")]
    public async Task Logout_invalidates_session_including_copied_cookie()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var client = await app.LoginAsync("student1");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/reservations/mine")).StatusCode);

        // El "atacante" copia la cookie de sesión antes del logout.
        var copied = client.AuthCookie();
        Assert.NotNull(copied);
        var stolenCookies = new CookieContainer();
        stolenCookies.Add(ApiClient.BaseAddress, new Cookie(copied!.Name, copied.Value));
        var attacker = new ApiClient(app, stolenCookies);
        Assert.Equal(HttpStatusCode.OK, (await attacker.GetAsync("/api/reservations/mine")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.LogoutAsync()).StatusCode);

        await Asserts.ProblemAsync(await client.GetAsync("/api/reservations/mine"), HttpStatusCode.Unauthorized, Problems.Unauthenticated);
        await Asserts.ProblemAsync(await attacker.GetAsync("/api/reservations/mine"), HttpStatusCode.Unauthorized, Problems.Unauthenticated);
    }

    [Fact(DisplayName = "IT-AUT-03 studentId/role enviados por el cliente se ignoran (BR-AUT-001)")]
    public async Task Client_supplied_identity_is_ignored()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var itemId = await app.ItemIdAsync("CAM-01");
        var student2Id = await app.WithDbAsync(db => db.Users.Where(u => u.UserName == "student2").Select(u => u.Id).SingleAsync());
        var student1Id = await app.WithDbAsync(db => db.Users.Where(u => u.UserName == "student1").Select(u => u.Id).SingleAsync());

        var student1 = await app.LoginAsync("student1");
        var response = await student1.PostAsync("/api/reservations", new { equipmentItemId = itemId, studentId = student2Id, role = "Staff" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var owner = await app.WithDbAsync(db => db.Reservations.Where(r => r.EquipmentItemId == itemId).Select(r => r.StudentId).SingleAsync());
        Assert.Equal(student1Id, owner);

        var student2 = await app.LoginAsync("student2");
        var mine2 = await student2.Http.GetFromJsonAsync<List<ReservationSummary>>("/api/reservations/mine");
        Assert.Empty(mine2!);
    }

    [Fact(DisplayName = "IT-AUT-04 /me devuelve el rol de la sesión; anónimo → 401")]
    public async Task Me_returns_role()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        await Asserts.ProblemAsync(await app.NewClient().GetAsync("/api/auth/me"), HttpStatusCode.Unauthorized, Problems.Unauthenticated);

        var staff = await app.LoginAsync("staff1");
        var me = await staff.Http.GetFromJsonAsync<MeResponse>("/api/auth/me");
        Assert.Equal("Staff", me!.Role);
        Assert.Equal("Desk Staff", me.DisplayName);
    }

    [Fact(DisplayName = "IT-SEC-01 POST sin token CSRF → 403 y sin cambios (NFR-SEC-002)")]
    public async Task Post_without_csrf_is_rejected()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var itemId = await app.ItemIdAsync("CAM-01");

        var noCsrfLogin = await app.NewClient().PostAsync("/api/auth/login", new { userName = "student1", password = TestPasswords.Student1 }, withCsrf: false);
        await Asserts.ProblemAsync(noCsrfLogin, HttpStatusCode.Forbidden, Problems.Forbidden);

        var student = await app.LoginAsync("student1");
        var response = await student.PostAsync("/api/reservations", new { equipmentItemId = itemId }, withCsrf: false);
        await Asserts.ProblemAsync(response, HttpStatusCode.Forbidden, Problems.Forbidden);

        Assert.Equal(0, await app.WithDbAsync(db => db.Reservations.CountAsync()));
    }
}
