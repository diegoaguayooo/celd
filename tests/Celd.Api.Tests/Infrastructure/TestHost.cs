using System.Net;
using System.Net.Http.Json;
using Celd.Api.Contracts;
using Celd.Api.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Celd.Api.Tests.Infrastructure;

/// <summary>
/// Un solo contenedor de PostgreSQL real (Testcontainers) para toda la corrida.
/// Cada prueba crea SU PROPIA base de datos dentro de ese contenedor, así no se ensucian entre sí.
/// NUNCA se usa el proveedor InMemory (CLAUDE.md, NFR-REL-001).
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    public PostgreSqlContainer Container { get; } = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public Task InitializeAsync() => Container.StartAsync();

    public Task DisposeAsync() => Container.DisposeAsync().AsTask();

    public async Task<string> CreateDatabaseAsync()
    {
        var name = "celd_" + Guid.NewGuid().ToString("N");
        await using var conn = new NpgsqlConnection(Container.GetConnectionString());
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"CREATE DATABASE \"{name}\"";
        await cmd.ExecuteNonQueryAsync();

        return new NpgsqlConnectionStringBuilder(Container.GetConnectionString()) { Database = name }.ConnectionString;
    }
}

[CollectionDefinition("postgres")]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture> { }

/// <summary>Contraseñas generadas en cada corrida: no hay contraseñas fijas en el repo.</summary>
public static class TestPasswords
{
    public static readonly string Student1 = "S1-" + Guid.NewGuid().ToString("N");
    public static readonly string Student2 = "S2-" + Guid.NewGuid().ToString("N");
    public static readonly string Staff = "ST-" + Guid.NewGuid().ToString("N");
}

/// <summary>La API real (Program.cs completo) apuntando a una base de datos de prueba.</summary>
public sealed class CeldApp(string connectionString, IReadOnlyDictionary<string, string?>? settings = null) : WebApplicationFactory<Program>
{
    public string ConnectionString { get; } = connectionString;

    /// <summary>Arranca la API con configuración extra para una prueba (p. ej. límites de ADR-004 o CR-01).</summary>
    public static async Task<CeldApp> StartAsync(PostgresFixture fixture, IReadOnlyDictionary<string, string?>? settings = null)
    {
        var app = new CeldApp(await fixture.CreateDatabaseAsync(), settings);
        _ = app.Server; // arranca el host: crea el schema y corre el seed
        return app;
    }

    /// <summary>Arranca otra instancia de la API sobre la MISMA base de datos (IT-DATA-02, IT-SEC-07d).</summary>
    public static CeldApp Restart(string connectionString, IReadOnlyDictionary<string, string?>? settings = null)
    {
        var app = new CeldApp(connectionString, settings);
        _ = app.Server;
        return app;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Celd", ConnectionString);
        builder.UseSetting("Seed:Student1Password", TestPasswords.Student1);
        builder.UseSetting("Seed:Student2Password", TestPasswords.Student2);
        builder.UseSetting("Seed:StaffPassword", TestPasswords.Staff);
        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
        {
            builder.UseSetting(key, value);
        }

        // Solo en pruebas: simula clientes en redes distintas (IT-SEC-07c/07d). En producción la IP la pone
        // ForwardedHeaders con la cabecera de la plataforma; TestServer no tiene IP de cliente.
        builder.ConfigureServices(services => services.AddTransient<IStartupFilter, TestClientIpStartupFilter>());
    }

    /// <summary>Cliente nuevo. Con <paramref name="clientIp"/>, sus peticiones llegan como si vinieran de esa IP.</summary>
    public ApiClient NewClient(string? clientIp = null) => new(this, clientIp: clientIp);

    public async Task<ApiClient> LoginAsync(string userName)
    {
        var client = NewClient();
        var password = userName switch
        {
            "student1" => TestPasswords.Student1,
            "student2" => TestPasswords.Student2,
            "staff1" => TestPasswords.Staff,
            _ => throw new ArgumentOutOfRangeException(nameof(userName)),
        };
        var response = await client.LoginAsync(userName, password);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return client;
    }

    /// <summary>Acceso directo a la BD para verificar el estado persistido (no pasa por la API).</summary>
    public async Task<T> WithDbAsync<T>(Func<CeldDbContext, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CeldDbContext>();
        return await action(db);
    }

    public async Task ExecuteSqlAsync(string sql)
    {
        await using var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<Guid> ItemIdAsync(string assetCode) =>
        await WithDbAsync(db => db.EquipmentItems.Where(i => i.AssetCode == assetCode).Select(i => i.Id).SingleAsync());
}

/// <summary>
/// Cliente HTTP con su propio CookieContainer (para poder copiar la cookie en IT-AUT-02) y que
/// manda el token CSRF en cada POST, como lo hace la SPA.
/// </summary>
public sealed class ApiClient
{
    public static readonly Uri BaseAddress = new("http://localhost");

    private string? _csrf;

    public ApiClient(CeldApp app, CookieContainer? cookies = null, string? clientIp = null)
    {
        Cookies = cookies ?? new CookieContainer();
        Http = app.CreateDefaultClient(BaseAddress, new CookieContainerHandler(Cookies));
        if (clientIp is not null)
        {
            Http.DefaultRequestHeaders.Add(TestClientIpStartupFilter.Header, clientIp);
        }
    }

    public CookieContainer Cookies { get; }

    public HttpClient Http { get; }

    public async Task RefreshCsrfAsync()
    {
        var response = await Http.GetFromJsonAsync<CsrfResponse>("/api/auth/csrf");
        _csrf = response!.Token;
    }

    public async Task<HttpResponseMessage> LoginAsync(string userName, string password)
    {
        await RefreshCsrfAsync();
        var response = await PostAsync("/api/auth/login", new { userName, password });
        await RefreshCsrfAsync(); // el token queda ligado al usuario nuevo
        return response;
    }

    public async Task<HttpResponseMessage> LogoutAsync()
    {
        var response = await PostAsync("/api/auth/logout");
        await RefreshCsrfAsync();
        return response;
    }

    public Task<HttpResponseMessage> GetAsync(string path) => Http.GetAsync(path);

    public async Task<HttpResponseMessage> PostAsync(string path, object? body = null, bool withCsrf = true)
    {
        if (withCsrf && _csrf is null)
        {
            await RefreshCsrfAsync();
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        if (withCsrf)
        {
            request.Headers.Add("X-CSRF-TOKEN", _csrf);
        }

        return await Http.SendAsync(request);
    }

    /// <summary>POST con un body JSON escrito a mano (para probar límites del servidor), con CSRF.</summary>
    public async Task<HttpResponseMessage> PostRawJsonAsync(string path, string json)
    {
        if (_csrf is null)
        {
            await RefreshCsrfAsync();
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("X-CSRF-TOKEN", _csrf);
        return await Http.SendAsync(request);
    }

    public Task<HttpResponseMessage> ReserveAsync(Guid itemId) =>
        PostAsync("/api/reservations", new { equipmentItemId = itemId });

    public async Task<ReservationDetail> ReserveOkAsync(Guid itemId)
    {
        var response = await ReserveAsync(itemId);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ReservationDetail>())!;
    }

    public Cookie? AuthCookie() => Cookies.GetCookies(BaseAddress)["celd.auth"];
}

/// <summary>
/// Solo en pruebas: toma la IP del cliente de la cabecera X-Test-Client-IP, así una prueba puede simular varias
/// redes contra el mismo TestServer. No existe en la API real.
/// </summary>
public sealed class TestClientIpStartupFilter : IStartupFilter
{
    public const string Header = "X-Test-Client-IP";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (HttpContext context, Func<Task> nextMiddleware) =>
        {
            if (context.Request.Headers.TryGetValue(Header, out var value) && IPAddress.TryParse(value.ToString(), out var ip))
            {
                context.Connection.RemoteIpAddress = ip;
            }

            await nextMiddleware();
        });
        next(app);
    };
}
