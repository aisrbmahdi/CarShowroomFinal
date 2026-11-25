using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarShowroom.Migrations
{
    /// <inheritdoc />
    public partial class AddTimeCreateAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CreateAt",
                table: "PowerOfAttorneyTypes",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdateAt",
                table: "PowerOfAttorneyTypes",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreateAt",
                table: "Documents",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RegisteredAt",
                table: "Documents",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdateAt",
                table: "Documents",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "BuyAt",
                table: "Customers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreateAt",
                table: "Customers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdateAt",
                table: "Customers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreateAt",
                table: "Cars",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SoldAt",
                table: "Cars",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdateAt",
                table: "Cars",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreateAt",
                table: "CarPositions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdateAt",
                table: "CarPositions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreateAt",
                table: "Agents",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdateAt",
                table: "Agents",
                type: "datetime2",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "CarPositions",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "CreateAt", "UpdateAt" },
                values: new object[] { new DateTime(2026, 7, 3, 5, 43, 49, 533, DateTimeKind.Local).AddTicks(6863), null });

            migrationBuilder.UpdateData(
                table: "CarPositions",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "CreateAt", "UpdateAt" },
                values: new object[] { new DateTime(2026, 7, 3, 5, 43, 49, 533, DateTimeKind.Local).AddTicks(6912), null });

            migrationBuilder.UpdateData(
                table: "PowerOfAttorneyTypes",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "CreateAt", "UpdateAt" },
                values: new object[] { new DateTime(2026, 7, 3, 5, 43, 49, 533, DateTimeKind.Local).AddTicks(7057), null });

            migrationBuilder.UpdateData(
                table: "PowerOfAttorneyTypes",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "CreateAt", "UpdateAt" },
                values: new object[] { new DateTime(2026, 7, 3, 5, 43, 49, 533, DateTimeKind.Local).AddTicks(7060), null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreateAt",
                table: "PowerOfAttorneyTypes");

            migrationBuilder.DropColumn(
                name: "UpdateAt",
                table: "PowerOfAttorneyTypes");

            migrationBuilder.DropColumn(
                name: "CreateAt",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "RegisteredAt",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "UpdateAt",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "BuyAt",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "CreateAt",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "UpdateAt",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "CreateAt",
                table: "Cars");

            migrationBuilder.DropColumn(
                name: "SoldAt",
                table: "Cars");

            migrationBuilder.DropColumn(
                name: "UpdateAt",
                table: "Cars");

            migrationBuilder.DropColumn(
                name: "CreateAt",
                table: "CarPositions");

            migrationBuilder.DropColumn(
                name: "UpdateAt",
                table: "CarPositions");

            migrationBuilder.DropColumn(
                name: "CreateAt",
                table: "Agents");

            migrationBuilder.DropColumn(
                name: "UpdateAt",
                table: "Agents");
        }
    }
}
