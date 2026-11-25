using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarShowroom.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueConstraintAndFixStringLengths : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Drop foreign key from Customers to Cars
            migrationBuilder.DropForeignKey(
                name: "FK_Customers_Cars_CarChassisNumber",
                table: "Customers");

            migrationBuilder.DropIndex(
                name: "IX_Customers_CarChassisNumber",
                table: "Customers");

            // 2. Drop foreign key from Documents to Customers (depends on NationalCode)
            migrationBuilder.DropForeignKey(
                name: "FK_Documents_Customers_CustomerNationalCode",
                table: "Documents");

            // 3. Drop the primary key on Customers (depends on NationalCode)
            migrationBuilder.DropPrimaryKey(
                name: "PK_Customers",
                table: "Customers");

            // 4. Alter the columns (now no constraints depend on them)
            migrationBuilder.AlterColumn<string>(
                name: "CustomerNationalCode",
                table: "Documents",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.AlterColumn<string>(
                name: "NationalCode",
                table: "Customers",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            // 5. Re‑add the primary key on Customers.NationalCode
            migrationBuilder.AddPrimaryKey(
                name: "PK_Customers",
                table: "Customers",
                column: "NationalCode");

            // 6. Re‑add the foreign key from Documents to Customers
            migrationBuilder.AddForeignKey(
                name: "FK_Documents_Customers_CustomerNationalCode",
                table: "Documents",
                column: "CustomerNationalCode",
                principalTable: "Customers",
                principalColumn: "NationalCode",
                onDelete: ReferentialAction.Cascade);   // Use same ON DELETE as original

            // 7. Create unique index on Customers.CarChassisNumber (as originally intended)
            migrationBuilder.CreateIndex(
                name: "IX_Customers_CarChassisNumber",
                table: "Customers",
                column: "CarChassisNumber",
                unique: true,
                filter: "[CarChassisNumber] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Reverse order

            // 1. Drop the unique index
            migrationBuilder.DropIndex(
                name: "IX_Customers_CarChassisNumber",
                table: "Customers");

            // 2. Drop foreign key from Documents to Customers
            migrationBuilder.DropForeignKey(
                name: "FK_Documents_Customers_CustomerNationalCode",
                table: "Documents");

            // 3. Drop primary key on Customers
            migrationBuilder.DropPrimaryKey(
                name: "PK_Customers",
                table: "Customers");

            // 4. Revert columns to original types
            migrationBuilder.AlterColumn<string>(
                name: "CustomerNationalCode",
                table: "Documents",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(10)",
                oldMaxLength: 10);

            migrationBuilder.AlterColumn<string>(
                name: "NationalCode",
                table: "Customers",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(10)",
                oldMaxLength: 10);

            // 5. Re‑add primary key on Customers.NationalCode
            migrationBuilder.AddPrimaryKey(
                name: "PK_Customers",
                table: "Customers",
                column: "NationalCode");

            // 6. Re‑add foreign key from Documents to Customers
            migrationBuilder.AddForeignKey(
                name: "FK_Documents_Customers_CustomerNationalCode",
                table: "Documents",
                column: "CustomerNationalCode",
                principalTable: "Customers",
                principalColumn: "NationalCode",
                onDelete: ReferentialAction.Cascade);

            // 7. Re‑create original index and foreign key for Customers to Cars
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
    }
}