using System.Data;
using Microsoft.EntityFrameworkCore;

namespace Celd.Api.Data;

/// <summary>
/// Crea el schema "celd" y sus tablas si todavía no existen, usando el script que EF Core
/// genera desde el modelo (así no hay DDL escrito a mano que se desincronice).
///
/// Por qué no EnsureCreated(): en Supabase la base de datos ya tiene tablas en otros schemas
/// (auth, storage), y EnsureCreated() de Npgsql no crea nada si encuentra cualquier tabla.
///
/// DEUDA CONOCIDA: esto no maneja cambios de esquema. Antes del despliegue (Week 4) hay que
/// generar migraciones con `dotnet ef migrations add InitialCreate`. Ver docs/week2.
/// </summary>
public static class DatabaseInitializer
{
    public static async Task EnsureSchemaAsync(CeldDbContext db, ILogger logger, CancellationToken ct = default)
    {
        var connection = db.Database.GetDbConnection();
        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere)
        {
            await connection.OpenAsync(ct);
        }

        try
        {
            await using (var check = connection.CreateCommand())
            {
                check.CommandText = "SELECT to_regclass('celd.\"Reservations\"') IS NOT NULL";
                var exists = (bool)(await check.ExecuteScalarAsync(ct))!;
                if (exists)
                {
                    return;
                }
            }

            logger.LogInformation("Creando el schema celd desde el modelo de EF Core.");
            await using var create = connection.CreateCommand();
            create.CommandText = db.Database.GenerateCreateScript();
            await create.ExecuteNonQueryAsync(ct);
        }
        finally
        {
            if (openedHere)
            {
                await connection.CloseAsync();
            }
        }
    }
}
