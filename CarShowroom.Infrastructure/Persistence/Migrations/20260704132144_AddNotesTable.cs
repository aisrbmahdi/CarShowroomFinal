using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarShowroom.Migrations
{
    /// <inheritdoc />
    public partial class AddNotesTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Notes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DueDateTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsNotified = table.Column<bool>(type: "bit", nullable: false),
                    IsCompleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notes", x => x.Id);
                });

            migrationBuilder.UpdateData(
                table: "CarPositions",
                keyColumn: "Id",
                keyValue: 1,
                column: "CreateAt",
                value: new DateTime(2026, 7, 4, 6, 21, 43, 448, DateTimeKind.Local).AddTicks(405));

            migrationBuilder.UpdateData(
                table: "CarPositions",
                keyColumn: "Id",
                keyValue: 2,
                column: "CreateAt",
                value: new DateTime(2026, 7, 4, 6, 21, 43, 448, DateTimeKind.Local).AddTicks(452));

            migrationBuilder.UpdateData(
                table: "PowerOfAttorneyTypes",
                keyColumn: "Id",
                keyValue: 1,
                column: "CreateAt",
                value: new DateTime(2026, 7, 4, 6, 21, 43, 448, DateTimeKind.Local).AddTicks(598));

            migrationBuilder.UpdateData(
                table: "PowerOfAttorneyTypes",
                keyColumn: "Id",
                keyValue: 2,
                column: "CreateAt",
                value: new DateTime(2026, 7, 4, 6, 21, 43, 448, DateTimeKind.Local).AddTicks(603));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Notes");

            migrationBuilder.UpdateData(
                table: "CarPositions",
                keyColumn: "Id",
                keyValue: 1,
                column: "CreateAt",
                value: new DateTime(2026, 7, 3, 5, 43, 49, 533, DateTimeKind.Local).AddTicks(6863));

            migrationBuilder.UpdateData(
                table: "CarPositions",
                keyColumn: "Id",
                keyValue: 2,
                column: "CreateAt",
                value: new DateTime(2026, 7, 3, 5, 43, 49, 533, DateTimeKind.Local).AddTicks(6912));

            migrationBuilder.UpdateData(
                table: "PowerOfAttorneyTypes",
                keyColumn: "Id",
                keyValue: 1,
                column: "CreateAt",
                value: new DateTime(2026, 7, 3, 5, 43, 49, 533, DateTimeKind.Local).AddTicks(7057));

            migrationBuilder.UpdateData(
                table: "PowerOfAttorneyTypes",
                keyColumn: "Id",
                keyValue: 2,
                column: "CreateAt",
                value: new DateTime(2026, 7, 3, 5, 43, 49, 533, DateTimeKind.Local).AddTicks(7060));
        }
    }
}
