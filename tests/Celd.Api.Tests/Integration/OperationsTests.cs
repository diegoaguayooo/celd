using System.Net;
using System.Net.Http.Json;
using Celd.Api.Data;
using Celd.Api.Errors;
using Celd.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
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
            // El inicializador viejo creaba el modelo de InitialCreate: la tabla de llaves de Data Protection
            // (migración posterior) no existía todavía.
            await legacy.Database.ExecuteSqlRawAsync("DROP TABLE celd.\"DataProtectionKeys\"");
            // Tampoco existían las columnas de plazos de CR-02 (migración ReservationDeadlines, ADR-007).
            await legacy.Database.ExecuteSqlRawAsync("ALTER TABLE celd.\"Reservations\" DROP COLUMN \"PickupDeadlineUtc\", DROP COLUMN \"DueAtUtc\"");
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

    [Fact(DisplayName = "IT-SEC-04 una sesión emitida por una instancia del API sirve en otra (llaves de Data Protection en la BD)")]
    public async Task Session_works_across_instances()
    {
        await using var first = await CeldApp.StartAsync(fixture);
        var staff = await first.LoginAsync("staff1");

        // Las llaves que cifran la cookie quedaron en la BD compartida, no en el disco de la instancia.
        Assert.True(await first.WithDbAsync(db => db.DataProtectionKeys.AnyAsync()));

        // Otra instancia sobre la misma BD acepta la misma cookie (H5-09: en Vercel daba 401).
        await using var second = CeldApp.Restart(first.ConnectionString);
        var sameCookie = new ApiClient(second, staff.Cookies);
        Assert.Equal(HttpStatusCode.OK, (await sameCookie.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await sameCookie.GetAsync("/api/staff/reservations")).StatusCode);
    }

    [Fact(DisplayName = "IT-DATA-04 tres instancias arrancando a la vez sobre una BD vacía: migran y siembran una sola vez")]
    public async Task Concurrent_startup_migrates_and_seeds_once()
    {
        var cs = await fixture.CreateDatabaseAsync();

        var apps = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => Task.Run(() => CeldApp.Restart(cs))));
        try
        {
            var (migrations, items, users) = await apps[0].WithDbAsync(async db =>
                ((await db.Database.GetAppliedMigrationsAsync()).Count(), await db.EquipmentItems.CountAsync(), await db.Users.CountAsync()));
            Assert.Equal(await apps[0].WithDbAsync(db => Task.FromResult(db.Database.GetMigrations().Count())), migrations);
            Assert.Equal(Seed.Items.Length, items);
            Assert.Equal(3, users);
        }
        finally
        {
            foreach (var app in apps)
            {
                await app.DisposeAsync();
            }
        }
    }

    [Fact(DisplayName = "IT-SEC-05 Seed:ResetPasswords cambia la contraseña demo y cierra las sesiones; sin el flag no cambia nada")]
    public async Task Seed_reset_passwords_changes_password_and_revokes_sessions()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var session = await app.LoginAsync("student1");
        Assert.Equal(HttpStatusCode.OK, (await session.GetAsync("/api/reservations/mine")).StatusCode);
        const string newPassword = "pino-cacao-faro-trigo-47";

        Task ReseedAsync(bool reset) => app.WithDbAsync(async db =>
        {
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Seed:Student1Password"] = newPassword,
                ["Seed:Student2Password"] = TestPasswords.Student2,
                ["Seed:StaffPassword"] = TestPasswords.Staff,
                ["Seed:ResetPasswords"] = reset ? "true" : "false",
            }).Build();
            await Seed.RunAsync(db, config, NullLogger.Instance);
            return true;
        });

        // Sin el flag, el seed no toca usuarios que ya existen.
        await ReseedAsync(reset: false);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.NewClient().LoginAsync("student1", newPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await session.GetAsync("/api/reservations/mine")).StatusCode);

        // Con el flag: la contraseña nueva entra, la vieja ya no, y la sesión abierta muere (SecurityStamp rotado).
        var stampBefore = await app.WithDbAsync(db => db.Users.Where(u => u.UserName == "student2").Select(u => u.SecurityStamp).SingleAsync());
        await ReseedAsync(reset: true);
        Assert.Equal(HttpStatusCode.OK, (await app.NewClient().LoginAsync("student1", newPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.NewClient().LoginAsync("student1", TestPasswords.Student1)).StatusCode);
        await Asserts.ProblemAsync(await session.GetAsync("/api/reservations/mine"), HttpStatusCode.Unauthorized, Problems.Unauthenticated);

        // A quien ya tenía esa contraseña no se le cierra la sesión.
        var stampAfter = await app.WithDbAsync(db => db.Users.Where(u => u.UserName == "student2").Select(u => u.SecurityStamp).SingleAsync());
        Assert.Equal(stampBefore, stampAfter);
    }

    [Fact(DisplayName = "IT-SEC-06 bruckman se crea como Student solo si Seed:BruckmanPassword existe, y no entra a lo de Staff")]
    public async Task Seed_creates_optional_bruckman_student_only_when_configured()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var password = "BR-" + Guid.NewGuid().ToString("N");

        Task ReseedAsync(string? bruckmanPassword) => app.WithDbAsync(async db =>
        {
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Seed:Student1Password"] = TestPasswords.Student1,
                ["Seed:Student2Password"] = TestPasswords.Student2,
                ["Seed:StaffPassword"] = TestPasswords.Staff,
                ["Seed:BruckmanPassword"] = bruckmanPassword,
            }).Build();
            await Seed.RunAsync(db, config, NullLogger.Instance);
            return true;
        });

        // Sin la variable (como en CI y en local) no se crea, y el login se rechaza igual que cualquier usuario inexistente.
        Assert.False(await app.WithDbAsync(db => db.Users.AnyAsync(u => u.UserName == "bruckman")));
        await ReseedAsync(null);
        Assert.False(await app.WithDbAsync(db => db.Users.AnyAsync(u => u.UserName == "bruckman")));

        // Con la variable: existe con rol Student, entra, y el rol sale de la sesión.
        await ReseedAsync(password);
        Assert.Equal("Student", await app.WithDbAsync(db => db.Users.Where(u => u.UserName == "bruckman").Select(u => u.Role).SingleAsync()));
        var bruckman = app.NewClient();
        Assert.Equal(HttpStatusCode.OK, (await bruckman.LoginAsync("bruckman", password)).StatusCode);
        var me = await bruckman.Http.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/auth/me");
        Assert.Equal("Student", me.GetProperty("role").GetString());
        Assert.Equal(HttpStatusCode.OK, (await bruckman.GetAsync("/api/reservations/mine")).StatusCode);
        await Asserts.ProblemAsync(await bruckman.GetAsync("/api/staff/reservations"), HttpStatusCode.Forbidden, Problems.Forbidden);

        // Correr el seed otra vez no lo duplica ni le cambia la contraseña.
        await ReseedAsync("otra-" + Guid.NewGuid().ToString("N"));
        Assert.Equal(1, await app.WithDbAsync(db => db.Users.CountAsync(u => u.UserName == "bruckman")));
        Assert.Equal(HttpStatusCode.OK, (await app.NewClient().LoginAsync("bruckman", password)).StatusCode);
    }

    private static string Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(",", values) : "";
}
