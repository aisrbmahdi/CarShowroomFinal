using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarShowroom.Migrations
{
    /// <inheritdoc />
    public partial class UpdateCustomerBuyAtToDateTime : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "CarPositions",
                keyColumn: "Id",
                keyValue: 1,
                column: "CreateAt",
                value: new DateTime(2026, 7, 9, 2, 36, 15, 928, DateTimeKind.Local).AddTicks(8779));

            migrationBuilder.UpdateData(
                table: "CarPositions",
                keyColumn: "Id",
                keyValue: 2,
                column: "CreateAt",
                value: new DateTime(2026, 7, 9, 2, 36, 15, 928, DateTimeKind.Local).AddTicks(8827));

            migrationBuilder.UpdateData(
                table: "PowerOfAttorneyTypes",
                keyColumn: "Id",
                keyValue: 1,
                column: "CreateAt",
                value: new DateTime(2026, 7, 9, 2, 36, 15, 928, DateTimeKind.Local).AddTicks(8963));

            migrationBuilder.UpdateData(
                table: "PowerOfAttorneyTypes",
                keyColumn: "Id",
                keyValue: 2,
                column: "CreateAt",
                value: new DateTime(2026, 7, 9, 2, 36, 15, 928, DateTimeKind.Local).AddTicks(8966));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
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
    }
}
