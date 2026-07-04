using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarShowroom.Migrations
{
    /// <inheritdoc />
    public partial class AddCarToCustomer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CarChassisNumber",
                table: "Customers",
                type: "nvarchar(450)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Customers_CarChassisNumber",
                table: "Customers",
                column: "CarChassisNumber");

            migrationBuilder.AddForeignKey(
                name: "FK_Customers_Cars_CarChassisNumber",
                table: "Customers",
                column: "CarChassisNumber",
                principalTable: "Cars",
                principalColumn: "ChassisNumber");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Customers_Cars_CarChassisNumber",
                table: "Customers");

            migrationBuilder.DropIndex(
                name: "IX_Customers_CarChassisNumber",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "CarChassisNumber",
                table: "Customers");
        }
    }
}
