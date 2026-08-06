using CarShowroom.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarShowroom.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20260806010000_AddBusinessPlanSettings")]
    public partial class AddBusinessPlanSettings : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'BusinessPlanSettings', N'U') IS NULL
BEGIN
    CREATE TABLE [BusinessPlanSettings] (
        [Id] int NOT NULL,
        [ParkingCapacity] int NOT NULL,
        [TargetEntries] int NOT NULL,
        [TargetExits] int NOT NULL,
        [TargetDocuments] int NOT NULL,
        [PersianYear] int NOT NULL,
        [PersianMonth] int NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_BusinessPlanSettings] PRIMARY KEY ([Id])
    );
    INSERT INTO [BusinessPlanSettings]
        ([Id],[ParkingCapacity],[TargetEntries],[TargetExits],[TargetDocuments],[PersianYear],[PersianMonth],[UpdatedAt])
    VALUES (1, 0, 0, 0, 0, 1404, 1, '2026-08-05T00:00:00');
END
");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'BusinessPlanSettings', N'U') IS NOT NULL
    DROP TABLE [BusinessPlanSettings];
");
        }
    }
}
