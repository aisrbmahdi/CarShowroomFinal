using CarShowroom.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarShowroom.Migrations
{
    /// <summary>
    /// Speeds sold-cars report: filter CarPositionId = 2 ORDER BY SoldAt DESC.
    /// </summary>
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261124140000_AddCarPositionSoldAtIndex")]
    public partial class AddCarPositionSoldAtIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Cars_CarPositionId_SoldAt' AND object_id = OBJECT_ID(N'Cars'))
    CREATE INDEX [IX_Cars_CarPositionId_SoldAt] ON [Cars] ([CarPositionId], [SoldAt]);
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Cars_CarPositionId_SoldAt' AND object_id = OBJECT_ID(N'Cars'))
    DROP INDEX [IX_Cars_CarPositionId_SoldAt] ON [Cars];
");
        }
    }
}
