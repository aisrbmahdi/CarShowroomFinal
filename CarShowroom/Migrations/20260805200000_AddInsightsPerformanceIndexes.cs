using CarShowroom.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarShowroom.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20260805200000_AddInsightsPerformanceIndexes")]
    public partial class AddInsightsPerformanceIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Cars_EntryDate' AND object_id = OBJECT_ID(N'Cars'))
    CREATE INDEX [IX_Cars_EntryDate] ON [Cars] ([EntryDate]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Cars_CarPositionId_EntryDate' AND object_id = OBJECT_ID(N'Cars'))
    CREATE INDEX [IX_Cars_CarPositionId_EntryDate] ON [Cars] ([CarPositionId], [EntryDate]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CustomerCars_AssignedAt' AND object_id = OBJECT_ID(N'CustomerCars'))
    CREATE INDEX [IX_CustomerCars_AssignedAt] ON [CustomerCars] ([AssignedAt]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CustomerCars_CustomerId_AssignedAt' AND object_id = OBJECT_ID(N'CustomerCars'))
    CREATE INDEX [IX_CustomerCars_CustomerId_AssignedAt] ON [CustomerCars] ([CustomerId], [AssignedAt]);
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Cars_EntryDate' AND object_id = OBJECT_ID(N'Cars'))
    DROP INDEX [IX_Cars_EntryDate] ON [Cars];
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Cars_CarPositionId_EntryDate' AND object_id = OBJECT_ID(N'Cars'))
    DROP INDEX [IX_Cars_CarPositionId_EntryDate] ON [Cars];
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CustomerCars_AssignedAt' AND object_id = OBJECT_ID(N'CustomerCars'))
    DROP INDEX [IX_CustomerCars_AssignedAt] ON [CustomerCars];
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CustomerCars_CustomerId_AssignedAt' AND object_id = OBJECT_ID(N'CustomerCars'))
    DROP INDEX [IX_CustomerCars_CustomerId_AssignedAt] ON [CustomerCars];
");
        }
    }
}
