using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarShowroom.Migrations
{
    /// <inheritdoc />
    public partial class AddPerformanceIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Customers_CreateAt",
                table: "Customers",
                column: "CreateAt");

            migrationBuilder.CreateIndex(
                name: "IX_Cars_CreateAt",
                table: "Cars",
                column: "CreateAt");

            migrationBuilder.CreateIndex(
                name: "IX_Cars_Name",
                table: "Cars",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_Cars_CarPositionId_CreateAt",
                table: "Cars",
                columns: new[] { "CarPositionId", "CreateAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Documents_CreateAt",
                table: "Documents",
                column: "CreateAt");

            migrationBuilder.CreateIndex(
                name: "IX_Notes_DueDateTime",
                table: "Notes",
                column: "DueDateTime");

            migrationBuilder.CreateIndex(
                name: "IX_Notes_CreatedAt",
                table: "Notes",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Notes_IsNotified_IsCompleted_DueDateTime",
                table: "Notes",
                columns: new[] { "IsNotified", "IsCompleted", "DueDateTime" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Customers_CreateAt",
                table: "Customers");

            migrationBuilder.DropIndex(
                name: "IX_Cars_CreateAt",
                table: "Cars");

            migrationBuilder.DropIndex(
                name: "IX_Cars_Name",
                table: "Cars");

            migrationBuilder.DropIndex(
                name: "IX_Cars_CarPositionId_CreateAt",
                table: "Cars");

            migrationBuilder.DropIndex(
                name: "IX_Documents_CreateAt",
                table: "Documents");

            migrationBuilder.DropIndex(
                name: "IX_Notes_DueDateTime",
                table: "Notes");

            migrationBuilder.DropIndex(
                name: "IX_Notes_CreatedAt",
                table: "Notes");

            migrationBuilder.DropIndex(
                name: "IX_Notes_IsNotified_IsCompleted_DueDateTime",
                table: "Notes");
        }
    }
}
