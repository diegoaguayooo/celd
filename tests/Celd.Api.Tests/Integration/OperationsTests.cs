using System.Net;
using System.Net.Http.Json;
using Celd.Api.Data;
using Celd.Api.Errors;
using Celd.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Celd.Api.Tests.Integration;

/// <summary>Pruebas del hardening del Day 5 (docs/week5/02-hardening.md) y de las migraciones (ADR-003).</summary>
[Collection("postgres")]
public class OperationsTests(PostgresFixture fixture)
{
    [Fact(DisplayName = "IT-OPS-01 /api/health dice Healthy con la BD arriba y /api/version identifica el release")]
    public async Task Health_and_version()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var client = app.NewClient();

        var health = await client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Contains("Healthy", await health.Content.ReadAsStringAsync());

        var version = await client.Http.GetFromJsonAsync<Dictionary<string, string>>("/api/version");
        Assert.Equal("dev", version!["sha"]);   // sin Release__Sha configurado
    }

    [Fact(DisplayName = "IT-SEC-02 cabeceras de seguridad y no-store en respuestas OK y de error")]
    public async Task Security_headers_on_every_response()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var client = app.NewClient();

        foreach (var path in new[] { "/api/equipment", "/api/no-existe", "/api/reservations/mine" })
        {
            var response = await client.GetAsync(path);
            Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
            Assert.Equal("DENY", Header(response, "X-Frame-Options"));
            Assert.Equal("no-referrer", Header(response, "Referrer-Policy"));
            Assert.Contains("frame-ancestors 'none'", Header(response, "Content-Security-Policy"));
            Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        }
    }

    [Fact(DisplayName = "IT-SEC-03 un body de más de 64 KB se rechaza con 413 validation, no con 500")]
    public async Task Oversized_body_is_a_controlled_413()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var client = app.NewClient();
        await client.RefreshCsrfAsync();

        var body = "{\"userName\":\"" + new string('a', 100_000) + "\",\"password\":\"x\"}";
        var response = await client.PostRawJsonAsync("/api/auth/login", body);

        await Asserts.ProblemAsync(response, HttpStatusCode.RequestEntityTooLarge, Problems.Validation);
    }

    [Fact(DisplayName = "IT-DATA-03 una BD creada antes de ADR-003 se adopta sin perder datos (baseline de InitialCreate)")]
    public async Task Legacy_schema_is_baselined_without_data_loss()
    {
        // 1) Simula el inicializador viejo: tablas creadas con GenerateCreateScript(), sin historial de migraciones.
        var cs = await fixture.CreateDatabaseAsync();
        var options = new DbContextOptionsBuilder<CeldDbContext>();
        CeldDbContext.ConfigureNpgsql(options, cs);
        await using (var legacy = new CeldDbContext(options.Options))
        {
            await legacy.Database.ExecuteSqlRawAsync(legacy.Database.GenerateCreateScript());
            legacy.EquipmentItems.Add(new EquipmentItem { Id = Guid.NewGuid(), AssetCode = "OLD-01", Name = "Legacy Item", Category = "Accessory", Description = "" });
            await legacy.SaveChangesAsync();
        }

        // 2) El API nuevo arranca sobre esa BD: registra InitialCreate y no toca los datos.
        await using var app = CeldApp.Restart(cs);
        var (applied, items) = await app.WithDbAsync(async db =>
            ((await db.Database.GetAppliedMigrationsAsync()).ToList(), await db.EquipmentItems.Select(i => i.AssetCode).ToListAsync()));

        var all = await app.WithDbAsync(db => Task.FromResult(db.Database.GetMigrations().ToList()));
        Assert.Equal(all, applied);
        Assert.Equal(new[] { "OLD-01" }, items);   // el seed no agrega items si ya hay

        var student = await app.LoginAsync("student1");   // el seed sí creó los usuarios que faltaban
        Assert.Equal(HttpStatusCode.OK, (await student.GetAsync("/api/reservations/mine")).StatusCode);
    }

    private static string Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(",", values) : "";
}
