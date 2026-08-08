using CarShowroom.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarShowroom.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20260808120000_AddSocialTelegramTables")]
    public partial class AddSocialTelegramTables : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'SocialTelegramSettings', N'U') IS NULL
BEGIN
    CREATE TABLE [SocialTelegramSettings] (
        [Id] int NOT NULL,
        [ApiId] int NOT NULL,
        [ApiHash] nvarchar(100) NOT NULL,
        [PhoneNumber] nvarchar(30) NOT NULL,
        [AccountName] nvarchar(120) NULL,
        [IsConnected] bit NOT NULL,
        [LastSyncAt] datetime2 NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SocialTelegramSettings] PRIMARY KEY ([Id])
    );
END

IF OBJECT_ID(N'SocialTelegramChannels', N'U') IS NULL
BEGIN
    CREATE TABLE [SocialTelegramChannels] (
        [Id] int IDENTITY(1,1) NOT NULL,
        [TelegramChannelId] bigint NOT NULL,
        [AccessHash] bigint NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Username] nvarchar(100) NULL,
        [IsSelected] bit NOT NULL,
        [LastSyncedMessageId] int NULL,
        [LastSyncedAt] datetime2 NULL,
        [AddedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SocialTelegramChannels] PRIMARY KEY ([Id])
    );
    CREATE UNIQUE INDEX [IX_SocialTelegramChannels_TelegramChannelId] ON [SocialTelegramChannels] ([TelegramChannelId]);
END

IF OBJECT_ID(N'SocialTelegramMessages', N'U') IS NULL
BEGIN
    CREATE TABLE [SocialTelegramMessages] (
        [Id] bigint IDENTITY(1,1) NOT NULL,
        [ChannelId] int NOT NULL,
        [TelegramMessageId] int NOT NULL,
        [Text] nvarchar(max) NOT NULL,
        [ExtractedPhone] nvarchar(200) NULL,
        [ExtractedPrice] nvarchar(100) NULL,
        [ExtractedModel] nvarchar(150) NULL,
        [MessageDate] datetime2 NOT NULL,
        [SyncedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SocialTelegramMessages] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SocialTelegramMessages_Channels] FOREIGN KEY ([ChannelId]) REFERENCES [SocialTelegramChannels]([Id]) ON DELETE CASCADE
    );
    CREATE UNIQUE INDEX [IX_SocialTelegramMessages_Channel_Msg] ON [SocialTelegramMessages] ([ChannelId], [TelegramMessageId]);
    CREATE INDEX [IX_SocialTelegramMessages_MessageDate] ON [SocialTelegramMessages] ([MessageDate]);
END
");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'SocialTelegramMessages', N'U') IS NOT NULL DROP TABLE [SocialTelegramMessages];
IF OBJECT_ID(N'SocialTelegramChannels', N'U') IS NOT NULL DROP TABLE [SocialTelegramChannels];
IF OBJECT_ID(N'SocialTelegramSettings', N'U') IS NOT NULL DROP TABLE [SocialTelegramSettings];
");
        }
    }
}
