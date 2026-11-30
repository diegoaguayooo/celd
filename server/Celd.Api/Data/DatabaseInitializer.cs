using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Celd.Api.Data;

/// <summary>
/// Aplica las migraciones de EF Core al arrancar (ADR-003, resuelve H-06 / S-03).
///
/// Bases de datos creadas antes de ADR-003: el inicializador viejo creaba las tablas con
/// GenerateCreateScript() y no dejaba tabla de migraciones. Si encontramos las tablas de CELD pero no
/// el historial, registramos InitialCreate como ya aplicada ("baseline") y seguimos con las migraciones
/// siguientes. Así no se pierden datos ni se intenta crear lo que ya existe. Es seguro porque InitialCreate
/// se generó del mismo modelo que usaba el inicializador viejo.
///
/// Por qué no EnsureCreated(): en Supabase la base de datos ya tiene tablas en otros schemas
/// (auth, storage) y EnsureCreated() no crea nada si encuentra cualquier tabla.
/// </summary>
public static class DatabaseInitializer
{
    /// <summary>Clave del candado de PostgreSQL para el arranque ("CELD" en ASCII).</summary>
    private const long StartupLockKey = 0x43454C44;

    /// <summary>
    /// Migra (si <paramref name="migrate"/>) y siembra con un candado de sesión de PostgreSQL
    /// (<c>pg_advisory_lock</c>): con varias instancias arrancando a la vez, una sola hace el trabajo y las
    /// demás esperan y luego ven que no hay nada pendiente. Resuelve el riesgo de ADR-003 (IT-DATA-04).
    /// El candado es de la conexión: se libera solo si el proceso muere.
    /// </summary>
    public static async Task InitializeAsync(
        CeldDbContext db, bool migrate, Func<CancellationToken, Task> seed, ILogger logger, CancellationToken ct = default)
    {
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_lock({0})", new object[] { StartupLockKey }, ct);
            try
            {
                if (migrate)
                {
                    await MigrateAsync(db, logger, ct);
                }

                await seed(ct);
            }
            finally
            {
                await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_unlock({0})", new object[] { StartupLockKey }, CancellationToken.None);
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    public static async Task MigrateAsync(CeldDbContext db, ILogger logger, CancellationToken ct = default)
    {
        await BaselineLegacySchemaAsync(db, logger, ct);

        var pending = (await db.Database.GetPendingMigrationsAsync(ct)).ToList();
        if (pending.Count > 0)
        {
            logger.LogInformation("Aplicando {Count} migración(es): {Migrations}", pending.Count, string.Join(", ", pending));
        }

        await db.Database.MigrateAsync(ct);
    }

    private static async Task BaselineLegacySchemaAsync(CeldDbContext db, ILogger logger, CancellationToken ct)
    {
        var connection = db.Database.GetDbConnection();
        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere)
        {
            await connection.OpenAsync(ct);
        }

        try
        {
            var tablesExist = await ScalarBoolAsync(connection, $"SELECT to_regclass('{CeldDbContext.Schema}.\"Reservations\"') IS NOT NULL", ct);
            var historyExists = await ScalarBoolAsync(connection, $"SELECT to_regclass('{CeldDbContext.Schema}.\"__EFMigrationsHistory\"') IS NOT NULL", ct);
            if (!tablesExist || historyExists)
            {
                return;
            }

            var initial = db.Database.GetMigrations().First();
            logger.LogWarning("Schema creado antes de ADR-003: se registra {Migration} como aplicada (baseline).", initial);

            await using var cmd = connection.CreateCommand();
            cmd.CommandText =
                $"CREATE TABLE {CeldDbContext.Schema}.\"__EFMigrationsHistory\" (" +
                "\"MigrationId\" character varying(150) NOT NULL PRIMARY KEY, " +
                "\"ProductVersion\" character varying(32) NOT NULL); " +
                $"INSERT INTO {CeldDbContext.Schema}.\"__EFMigrationsHistory\" VALUES (@id, @version);";
            AddParameter(cmd, "id", initial);
            AddParameter(cmd, "version", ProductInfo.GetVersion());
            await cmd.ExecuteNonQueryAsync(ct);
        }
        finally
        {
            if (openedHere)
            {
                await connection.CloseAsync();
            }
        }
    }

    private static async Task<bool> ScalarBoolAsync(System.Data.Common.DbConnection connection, string sql, CancellationToken ct)
    {
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        return (bool)(await cmd.ExecuteScalarAsync(ct))!;
    }

    private static void AddParameter(System.Data.Common.DbCommand cmd, string name, object value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value;
        cmd.Parameters.Add(p);
    }
}
