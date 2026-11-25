using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using CarShowroom.Data;

#nullable disable

namespace CarShowroom.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20260803130000_AddNationalCodeAndSoldAtIndexes")]
    public partial class AddNationalCodeAndSoldAtIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Customers_NationalCode",
                table: "Customers",
                column: "NationalCode");

            migrationBuilder.CreateIndex(
                name: "IX_Cars_SoldAt",
                table: "Cars",
                column: "SoldAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Cars_SoldAt",
                table: "Cars");

            migrationBuilder.DropIndex(
                name: "IX_Customers_NationalCode",
                table: "Customers");
        }
    }
}
