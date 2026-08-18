using CarShowroom.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarShowroom.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20260806023000_AddEntertainmentGamification")]
    public partial class AddEntertainmentGamification : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'EntertainmentUserStats', N'U') IS NULL
BEGIN
    CREATE TABLE [EntertainmentUserStats] (
        [UserId] nvarchar(450) NOT NULL,
        [DisplayName] nvarchar(200) NOT NULL,
        [TotalPoints] int NOT NULL DEFAULT 0,
        [LoginStreak] int NOT NULL DEFAULT 0,
        [LastVisitDate] datetime2 NULL,
        [BadgesJson] nvarchar(500) NOT NULL DEFAULT '[]',
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_EntertainmentUserStats] PRIMARY KEY ([UserId])
    );
END

IF OBJECT_ID(N'EntertainmentScoreLogs', N'U') IS NULL
BEGIN
    CREATE TABLE [EntertainmentScoreLogs] (
        [Id] int IDENTITY(1,1) NOT NULL,
        [UserId] nvarchar(450) NOT NULL,
        [DisplayName] nvarchar(200) NOT NULL,
        [GameType] nvarchar(40) NOT NULL,
        [Points] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_EntertainmentScoreLogs] PRIMARY KEY ([Id])
    );
    CREATE INDEX [IX_EntertainmentScoreLogs_UserId] ON [EntertainmentScoreLogs] ([UserId]);
    CREATE INDEX [IX_EntertainmentScoreLogs_CreatedAt] ON [EntertainmentScoreLogs] ([CreatedAt]);
END
");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'EntertainmentScoreLogs', N'U') IS NOT NULL DROP TABLE [EntertainmentScoreLogs];
IF OBJECT_ID(N'EntertainmentUserStats', N'U') IS NOT NULL DROP TABLE [EntertainmentUserStats];
");
        }
    }
}
