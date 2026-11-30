using Celd.Api.Data;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Xunit;

namespace Celd.Api.Tests.Unit;

/// <summary>UT-CFG-01 (H5-10): arranque con la cadena tal cual; peticiones por el transaction pooler si se configura.</summary>
public class ConnectionStringTests
{
    private const string Session = "Host=aws-2-us-east-1.pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.ref;Password=p#[x]@y;SSL Mode=Require";

    private static IConfiguration Config(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value)).Append(new("ConnectionStrings:Celd", Session)))
            .Build();

    [Fact(DisplayName = "UT-CFG-01 sin Database:RuntimePort las peticiones usan la misma cadena (local, CI, pruebas)")]
    public void Without_runtime_port_runtime_equals_startup()
    {
        var config = Config();
        Assert.Equal(Session, CeldDbContext.RuntimeConnectionString(config));
    }

    [Fact(DisplayName = "UT-CFG-01 la conexión del arranque no usa pool (se cierra al terminar el arranque)")]
    public void Startup_connection_is_not_pooled()
    {
        var startup = new NpgsqlConnectionStringBuilder(CeldDbContext.StartupConnectionString(Config(("Database:RuntimePort", "6543"))));
        Assert.False(startup.Pooling);
        Assert.Equal(5432, startup.Port);   // el arranque sigue en el session pooler
    }

    [Fact(DisplayName = "UT-CFG-01 con Database:RuntimePort=6543 cambia solo el puerto, sin reset de sesión y con pool limitado")]
    public void With_runtime_port_uses_transaction_pooler()
    {
        var runtime = new NpgsqlConnectionStringBuilder(CeldDbContext.RuntimeConnectionString(Config(("Database:RuntimePort", "6543"))));
        var startup = new NpgsqlConnectionStringBuilder(Session);

        Assert.Equal(6543, runtime.Port);
        Assert.True(runtime.NoResetOnClose);
        Assert.Equal(10, runtime.MaxPoolSize);
        Assert.Equal((startup.Host, startup.Database, startup.Username, startup.Password, startup.SslMode),
                     (runtime.Host, runtime.Database, runtime.Username, runtime.Password, runtime.SslMode));
    }
}
