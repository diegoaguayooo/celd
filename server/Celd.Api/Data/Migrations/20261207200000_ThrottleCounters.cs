using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Celd.Api.Data.Migrations
{
    /// <summary>
    /// ADR-006: contador de intentos compartido por todas las instancias del API (login por IP y creación de
    /// reservas por usuario). La tabla NO es parte del modelo de EF Core: solo la usa Auth/RateLimits.cs con SQL
    /// propio (INSERT … ON CONFLICT … RETURNING), así que el snapshot del modelo no cambia.
    /// No guarda datos personales: la llave es la IP o el Id del usuario y el conteo de la ventana de 1 minuto,
    /// y las ventanas de más de 10 minutos se borran solas.
    /// </summary>
    [DbContext(typeof(CeldDbContext))]
    [Migration("20261207200000_ThrottleCounters")]
    public partial class ThrottleCounters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TABLE IF NOT EXISTS celd."ThrottleCounters" (
                    "Key" text NOT NULL,
                    "WindowStart" timestamp without time zone NOT NULL,
                    "Count" integer NOT NULL,
                    CONSTRAINT "PK_ThrottleCounters" PRIMARY KEY ("Key", "WindowStart")
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DROP TABLE IF EXISTS celd."ThrottleCounters";""");
        }
    }
}
