using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Celd.Api.Data.Migrations
{
    /// <summary>
    /// CR-02 (BR-RES-010/011, ADR-007): plazo de recogida y fecha de devolución de cada reserva. Columnas nulas:
    /// las reservas existentes y las creadas con la regla apagada no tienen plazo, así que nada vence de forma
    /// retroactiva. Solo agrega columnas, así que el código anterior sigue funcionando sobre este esquema (rollback).
    /// </summary>
    [DbContext(typeof(CeldDbContext))]
    [Migration("20261207210000_ReservationDeadlines")]
    public partial class ReservationDeadlines : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "PickupDeadlineUtc",
                schema: "celd",
                table: "Reservations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DueAtUtc",
                schema: "celd",
                table: "Reservations",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "PickupDeadlineUtc", schema: "celd", table: "Reservations");
            migrationBuilder.DropColumn(name: "DueAtUtc", schema: "celd", table: "Reservations");
        }
    }
}
