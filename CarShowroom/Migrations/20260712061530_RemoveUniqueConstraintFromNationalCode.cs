using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarShowroom.Migrations
{
    /// <inheritdoc />
    public partial class RemoveUniqueConstraintFromNationalCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Customers_NationalCode",
                table: "Customers");

            migrationBuilder.UpdateData(
                table: "CarPositions",
                keyColumn: "Id",
                keyValue: 1,
                column: "CreateAt",
                value: new DateTime(2026, 7, 12, 1, 15, 30, 433, DateTimeKind.Local).AddTicks(4846));

            migrationBuilder.UpdateData(
                table: "CarPositions",
                keyColumn: "Id",
                keyValue: 2,
                column: "CreateAt",
                value: new DateTime(2026, 7, 12, 1, 15, 30, 433, DateTimeKind.Local).AddTicks(4889));

            migrationBuilder.UpdateData(
                table: "PowerOfAttorneyTypes",
                keyColumn: "Id",
                keyValue: 1,
                column: "CreateAt",
                value: new DateTime(2026, 7, 12, 1, 15, 30, 433, DateTimeKind.Local).AddTicks(4992));

            migrationBuilder.UpdateData(
                table: "PowerOfAttorneyTypes",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "CreateAt", "Name" },
                values: new object[] { new DateTime(2026, 7, 12, 1, 15, 30, 433, DateTimeKind.Local).AddTicks(4995), "وکالت قطعی" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "CarPositions",
                keyColumn: "Id",
                keyValue: 1,
                column: "CreateAt",
                value: new DateTime(2026, 7, 12, 0, 14, 14, 348, DateTimeKind.Local).AddTicks(2659));

            migrationBuilder.UpdateData(
                table: "CarPositions",
                keyColumn: "Id",
                keyValue: 2,
                column: "CreateAt",
                value: new DateTime(2026, 7, 12, 0, 14, 14, 348, DateTimeKind.Local).AddTicks(2715));

            migrationBuilder.UpdateData(
                table: "PowerOfAttorneyTypes",
                keyColumn: "Id",
                keyValue: 1,
                column: "CreateAt",
                value: new DateTime(2026, 7, 12, 0, 14, 14, 348, DateTimeKind.Local).AddTicks(2861));

            migrationBuilder.UpdateData(
                table: "PowerOfAttorneyTypes",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "CreateAt", "Name" },
                values: new object[] { new DateTime(2026, 7, 12, 0, 14, 14, 348, DateTimeKind.Local).AddTicks(2864), "وکالت کاری" });

            migrationBuilder.CreateIndex(
                name: "IX_Customers_NationalCode",
                table: "Customers",
                column: "NationalCode",
                unique: true);
        }
    }
}
