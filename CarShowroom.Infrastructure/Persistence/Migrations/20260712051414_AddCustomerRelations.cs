using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarShowroom.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerRelations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Customers_Cars_CarChassisNumber",
                table: "Customers");

            migrationBuilder.DropIndex(
                name: "IX_Customers_CarChassisNumber",
                table: "Customers");

            migrationBuilder.CreateTable(
                name: "CustomerCars",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    CarChassisNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    RelationType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AssignedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerCars", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomerCars_Cars_CarChassisNumber",
                        column: x => x.CarChassisNumber,
                        principalTable: "Cars",
                        principalColumn: "ChassisNumber",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerCars_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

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

            migrationBuilder.CreateIndex(
                name: "IX_Cars_CustomerId",
                table: "Cars",
                column: "CustomerId",
                unique: true,
                filter: "[CustomerId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerCars_CarChassisNumber",
                table: "CustomerCars",
                column: "CarChassisNumber");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerCars_CustomerId_CarChassisNumber_RelationType",
                table: "CustomerCars",
                columns: new[] { "CustomerId", "CarChassisNumber", "RelationType" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Cars_Customers_CustomerId",
                table: "Cars",
                column: "CustomerId",
                principalTable: "Customers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Cars_Customers_CustomerId",
                table: "Cars");

            migrationBuilder.DropTable(
                name: "CustomerCars");

            migrationBuilder.DropIndex(
                name: "IX_Customers_NationalCode",
                table: "Customers");

            migrationBuilder.DropIndex(
                name: "IX_Cars_CustomerId",
                table: "Cars");

            migrationBuilder.UpdateData(
                table: "CarPositions",
                keyColumn: "Id",
                keyValue: 1,
                column: "CreateAt",
                value: new DateTime(2026, 7, 11, 22, 56, 10, 1, DateTimeKind.Local).AddTicks(5858));

            migrationBuilder.UpdateData(
                table: "CarPositions",
                keyColumn: "Id",
                keyValue: 2,
                column: "CreateAt",
                value: new DateTime(2026, 7, 11, 22, 56, 10, 1, DateTimeKind.Local).AddTicks(5901));

            migrationBuilder.UpdateData(
                table: "PowerOfAttorneyTypes",
                keyColumn: "Id",
                keyValue: 1,
                column: "CreateAt",
                value: new DateTime(2026, 7, 11, 22, 56, 10, 1, DateTimeKind.Local).AddTicks(6009));

            migrationBuilder.UpdateData(
                table: "PowerOfAttorneyTypes",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "CreateAt", "Name" },
                values: new object[] { new DateTime(2026, 7, 11, 22, 56, 10, 1, DateTimeKind.Local).AddTicks(6011), "وکالت قطعی" });

            migrationBuilder.CreateIndex(
                name: "IX_Customers_CarChassisNumber",
                table: "Customers",
                column: "CarChassisNumber",
                unique: true,
                filter: "[CarChassisNumber] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Customers_Cars_CarChassisNumber",
                table: "Customers",
                column: "CarChassisNumber",
                principalTable: "Cars",
                principalColumn: "ChassisNumber",
                onDelete: ReferentialAction.SetNull);
        }
    }
}
