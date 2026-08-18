using CarShowroom.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarShowroom.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20260809120000_SocialNetworksUx")]
    public partial class SocialNetworksUx : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF COL_LENGTH(N'SocialTelegramSettings', N'LastConnectivityOk') IS NULL
    ALTER TABLE [SocialTelegramSettings] ADD [LastConnectivityOk] bit NULL;
IF COL_LENGTH(N'SocialTelegramSettings', N'LastConnectivityAt') IS NULL
    ALTER TABLE [SocialTelegramSettings] ADD [LastConnectivityAt] datetime2 NULL;
IF COL_LENGTH(N'SocialTelegramSettings', N'LastConnectivityMessage') IS NULL
    ALTER TABLE [SocialTelegramSettings] ADD [LastConnectivityMessage] nvarchar(400) NULL;

IF COL_LENGTH(N'SocialTelegramChannels', N'LastSyncError') IS NULL
    ALTER TABLE [SocialTelegramChannels] ADD [LastSyncError] nvarchar(400) NULL;

IF COL_LENGTH(N'SocialTelegramMessages', N'IsHidden') IS NULL
    ALTER TABLE [SocialTelegramMessages] ADD [IsHidden] bit NOT NULL CONSTRAINT [DF_SocialTelegramMessages_IsHidden] DEFAULT(0);

IF OBJECT_ID(N'SocialTelegramSavedSearches', N'U') IS NULL
BEGIN
    CREATE TABLE [SocialTelegramSavedSearches] (
        [Id] int IDENTITY(1,1) NOT NULL,
        [Query] nvarchar(200) NOT NULL,
        [AlertEnabled] bit NOT NULL,
        [LastNotifiedMessageId] bigint NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SocialTelegramSavedSearches] PRIMARY KEY ([Id])
    );
    CREATE UNIQUE INDEX [IX_SocialTelegramSavedSearches_Query] ON [SocialTelegramSavedSearches] ([Query]);
END
");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'SocialTelegramSavedSearches', N'U') IS NOT NULL DROP TABLE [SocialTelegramSavedSearches];
IF COL_LENGTH(N'SocialTelegramMessages', N'IsHidden') IS NOT NULL
BEGIN
    ALTER TABLE [SocialTelegramMessages] DROP CONSTRAINT [DF_SocialTelegramMessages_IsHidden];
    ALTER TABLE [SocialTelegramMessages] DROP COLUMN [IsHidden];
END
IF COL_LENGTH(N'SocialTelegramChannels', N'LastSyncError') IS NOT NULL
    ALTER TABLE [SocialTelegramChannels] DROP COLUMN [LastSyncError];
IF COL_LENGTH(N'SocialTelegramSettings', N'LastConnectivityMessage') IS NOT NULL
    ALTER TABLE [SocialTelegramSettings] DROP COLUMN [LastConnectivityMessage];
IF COL_LENGTH(N'SocialTelegramSettings', N'LastConnectivityAt') IS NOT NULL
    ALTER TABLE [SocialTelegramSettings] DROP COLUMN [LastConnectivityAt];
IF COL_LENGTH(N'SocialTelegramSettings', N'LastConnectivityOk') IS NOT NULL
    ALTER TABLE [SocialTelegramSettings] DROP COLUMN [LastConnectivityOk];
");
        }
    }
}
