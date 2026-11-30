using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Celd.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "celd");

            migrationBuilder.CreateTable(
                name: "EquipmentItems",
                schema: "celd",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AssetCode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Category = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentItems", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                schema: "celd",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserName = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    PasswordHash = table.Column<string>(type: "text", nullable: false),
                    Role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    SecurityStamp = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Reservations",
                schema: "celd",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EquipmentItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reservations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Reservations_EquipmentItems_EquipmentItemId",
                        column: x => x.EquipmentItemId,
                        principalSchema: "celd",
                        principalTable: "EquipmentItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reservations_Users_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "celd",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReservationHistoryEvents",
                schema: "celd",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ReservationId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ResultingStatus = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReservationHistoryEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReservationHistoryEvents_Reservations_ReservationId",
                        column: x => x.ReservationId,
                        principalSchema: "celd",
                        principalTable: "Reservations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReservationHistoryEvents_Users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalSchema: "celd",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentItems_AssetCode",
                schema: "celd",
                table: "EquipmentItems",
                column: "AssetCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReservationHistoryEvents_ActorUserId",
                schema: "celd",
                table: "ReservationHistoryEvents",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ReservationHistoryEvents_ReservationId_OccurredAtUtc",
                schema: "celd",
                table: "ReservationHistoryEvents",
                columns: new[] { "ReservationId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_StudentId",
                schema: "celd",
                table: "Reservations",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "ux_reservations_one_active_per_item",
                schema: "celd",
                table: "Reservations",
                column: "EquipmentItemId",
                unique: true,
                filter: "\"Status\" IN ('Reserved', 'CheckedOut')");

            migrationBuilder.CreateIndex(
                name: "IX_Users_UserName",
                schema: "celd",
                table: "Users",
                column: "UserName",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReservationHistoryEvents",
                schema: "celd");

            migrationBuilder.DropTable(
                name: "Reservations",
                schema: "celd");

            migrationBuilder.DropTable(
                name: "EquipmentItems",
                schema: "celd");

            migrationBuilder.DropTable(
                name: "Users",
                schema: "celd");
        }
    }
}
