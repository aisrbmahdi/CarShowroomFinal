using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarShowroom.Migrations
{
    /// <inheritdoc />
    public partial class ChangeCustomerPrimaryKeyToId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // === DROP EXISTING CONSTRAINTS SAFELY ===

            // Drop all existing foreign keys
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Cars_Agents_AgentId')
                    ALTER TABLE [Cars] DROP CONSTRAINT [FK_Cars_Agents_AgentId];
                
                IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Cars_CarPositions_CarPositionId')
                    ALTER TABLE [Cars] DROP CONSTRAINT [FK_Cars_CarPositions_CarPositionId];
                
                IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Customers_Cars_CarChassisNumber')
                    ALTER TABLE [Customers] DROP CONSTRAINT [FK_Customers_Cars_CarChassisNumber];
                
                IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Documents_Cars_CarChassisNumber')
                    ALTER TABLE [Documents] DROP CONSTRAINT [FK_Documents_Cars_CarChassisNumber];
                
                IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Documents_Customers_CustomerNationalCode')
                    ALTER TABLE [Documents] DROP CONSTRAINT [FK_Documents_Customers_CustomerNationalCode];
                
                IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Documents_PowerOfAttorneyTypes_PowerOfAttorneyTypeId')
                    ALTER TABLE [Documents] DROP CONSTRAINT [FK_Documents_PowerOfAttorneyTypes_PowerOfAttorneyTypeId];
            ");

            // Drop indexes
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Documents_CustomerNationalCode' AND object_id = OBJECT_ID('Documents'))
                    DROP INDEX [IX_Documents_CustomerNationalCode] ON [Documents];
                
                IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Customers_CarChassisNumber' AND object_id = OBJECT_ID('Customers'))
                    DROP INDEX [IX_Customers_CarChassisNumber] ON [Customers];
            ");

            // Drop primary key
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'PK_Customers' AND object_id = OBJECT_ID('Customers'))
                    ALTER TABLE [Customers] DROP CONSTRAINT [PK_Customers];
            ");

            // Drop columns if they exist
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'CustomerNationalCode' AND object_id = OBJECT_ID('Documents'))
                    ALTER TABLE [Documents] DROP COLUMN [CustomerNationalCode];
                
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'CarChassisNumber' AND object_id = OBJECT_ID('Customers'))
                    ALTER TABLE [Customers] DROP COLUMN [CarChassisNumber];
            ");

            // === ALTER COLUMNS TO NULLABLE ===

            // Documents table
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'RecipientName' AND object_id = OBJECT_ID('Documents'))
                    ALTER TABLE [Documents] ALTER COLUMN [RecipientName] NVARCHAR(MAX) NULL;
                
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'PowerOfAttorneyTypeId' AND object_id = OBJECT_ID('Documents'))
                    ALTER TABLE [Documents] ALTER COLUMN [PowerOfAttorneyTypeId] INT NULL;
                
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'PowerOfAttorneyDuration' AND object_id = OBJECT_ID('Documents'))
                    ALTER TABLE [Documents] ALTER COLUMN [PowerOfAttorneyDuration] NVARCHAR(MAX) NULL;
                
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'DocumentsSendDate' AND object_id = OBJECT_ID('Documents'))
                    ALTER TABLE [Documents] ALTER COLUMN [DocumentsSendDate] DATETIME2 NULL;
                
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'DocumentSigningDate' AND object_id = OBJECT_ID('Documents'))
                    ALTER TABLE [Documents] ALTER COLUMN [DocumentSigningDate] DATETIME2 NULL;
                
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'DocumentDeliveryDate' AND object_id = OBJECT_ID('Documents'))
                    ALTER TABLE [Documents] ALTER COLUMN [DocumentDeliveryDate] DATETIME2 NULL;
                
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'Description' AND object_id = OBJECT_ID('Documents'))
                    ALTER TABLE [Documents] ALTER COLUMN [Description] NVARCHAR(MAX) NULL;
                
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'CarChassisNumber' AND object_id = OBJECT_ID('Documents'))
                    ALTER TABLE [Documents] ALTER COLUMN [CarChassisNumber] NVARCHAR(450) NULL;
            ");

            // Cars table
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'Owner' AND object_id = OBJECT_ID('Cars'))
                    ALTER TABLE [Cars] ALTER COLUMN [Owner] NVARCHAR(MAX) NULL;
                
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'EntryDate' AND object_id = OBJECT_ID('Cars'))
                    ALTER TABLE [Cars] ALTER COLUMN [EntryDate] DATETIME2 NULL;
                
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'CarPositionId' AND object_id = OBJECT_ID('Cars'))
                    ALTER TABLE [Cars] ALTER COLUMN [CarPositionId] INT NULL;
                
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'AgentId' AND object_id = OBJECT_ID('Cars'))
                    ALTER TABLE [Cars] ALTER COLUMN [AgentId] INT NULL;
            ");

            // === ADD NEW COLUMNS ===

            // Add CustomerId to Documents (nullable initially)
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.columns WHERE name = 'CustomerId' AND object_id = OBJECT_ID('Documents'))
                BEGIN
                    ALTER TABLE [Documents] ADD [CustomerId] INT NULL;
                END
            ");

            // Add Id to Customers
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.columns WHERE name = 'Id' AND object_id = OBJECT_ID('Customers'))
                BEGIN
                    ALTER TABLE [Customers] ADD [Id] INT NOT NULL IDENTITY(1,1);
                END
            ");

            // Add CustomerId to Cars
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.columns WHERE name = 'CustomerId' AND object_id = OBJECT_ID('Cars'))
                BEGIN
                    ALTER TABLE [Cars] ADD [CustomerId] INT NULL;
                END
            ");

            // === MIGRATE DATA ===
            // If you had data in Documents with CustomerNationalCode, migrate it to CustomerId
            // This requires a mapping table. If you have this data, uncomment and implement:
            /*
            migrationBuilder.Sql(@"
                -- Create a temporary mapping if needed
                -- This assumes you have a relationship between CustomerNationalCode and Id
                -- You'll need to adjust this based on your actual data
                UPDATE [Documents] 
                SET [CustomerId] = c.[Id]
                FROM [Documents] d
                INNER JOIN [Customers] c ON d.[CustomerNationalCode] = c.[NationalCode]
                WHERE d.[CustomerNationalCode] IS NOT NULL AND d.[CustomerNationalCode] != '';
            ");
            */

            // === ADD PRIMARY KEY ===
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'PK_Customers' AND object_id = OBJECT_ID('Customers'))
                BEGIN
                    ALTER TABLE [Customers] ADD CONSTRAINT [PK_Customers] PRIMARY KEY ([Id]);
                END
            ");

            // === ADD INDEXES ===
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Documents_CustomerId' AND object_id = OBJECT_ID('Documents'))
                BEGIN
                    CREATE INDEX [IX_Documents_CustomerId] ON [Documents] ([CustomerId]);
                END
                
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Cars_CustomerId' AND object_id = OBJECT_ID('Cars'))
                BEGIN
                    CREATE INDEX [IX_Cars_CustomerId] ON [Cars] ([CustomerId]);
                END
            ");

            // === ADD FOREIGN KEYS ===

            // FK_Documents_Customers_CustomerId - with NO CHECK first to allow existing data
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Documents_Customers_CustomerId')
                BEGIN
                    ALTER TABLE [Documents] ADD CONSTRAINT [FK_Documents_Customers_CustomerId] 
                    FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE SET NULL;
                    
                    -- Check existing data and update if needed
                    -- If there are documents with CustomerId that don't exist, set them to NULL
                    UPDATE [Documents] 
                    SET [CustomerId] = NULL 
                    WHERE [CustomerId] IS NOT NULL 
                    AND NOT EXISTS (SELECT 1 FROM [Customers] WHERE [Id] = [Documents].[CustomerId]);
                END
            ");

            // Other foreign keys
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Cars_Agents_AgentId')
                BEGIN
                    ALTER TABLE [Cars] ADD CONSTRAINT [FK_Cars_Agents_AgentId] 
                    FOREIGN KEY ([AgentId]) REFERENCES [Agents] ([Id]);
                END
                
                IF NOT EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Cars_CarPositions_CarPositionId')
                BEGIN
                    ALTER TABLE [Cars] ADD CONSTRAINT [FK_Cars_CarPositions_CarPositionId] 
                    FOREIGN KEY ([CarPositionId]) REFERENCES [CarPositions] ([Id]);
                END
                
                IF NOT EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Cars_Customers_CustomerId')
                BEGIN
                    ALTER TABLE [Cars] ADD CONSTRAINT [FK_Cars_Customers_CustomerId] 
                    FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE SET NULL;
                END
                
                IF NOT EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Documents_Cars_CarChassisNumber')
                BEGIN
                    ALTER TABLE [Documents] ADD CONSTRAINT [FK_Documents_Cars_CarChassisNumber] 
                    FOREIGN KEY ([CarChassisNumber]) REFERENCES [Cars] ([ChassisNumber]);
                END
                
                IF NOT EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Documents_PowerOfAttorneyTypes_PowerOfAttorneyTypeId')
                BEGIN
                    ALTER TABLE [Documents] ADD CONSTRAINT [FK_Documents_PowerOfAttorneyTypes_PowerOfAttorneyTypeId] 
                    FOREIGN KEY ([PowerOfAttorneyTypeId]) REFERENCES [PowerOfAttorneyTypes] ([Id]);
                END
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // === DROP FOREIGN KEYS ===
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Cars_Agents_AgentId')
                    ALTER TABLE [Cars] DROP CONSTRAINT [FK_Cars_Agents_AgentId];
                
                IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Cars_CarPositions_CarPositionId')
                    ALTER TABLE [Cars] DROP CONSTRAINT [FK_Cars_CarPositions_CarPositionId];
                
                IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Cars_Customers_CustomerId')
                    ALTER TABLE [Cars] DROP CONSTRAINT [FK_Cars_Customers_CustomerId];
                
                IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Documents_Cars_CarChassisNumber')
                    ALTER TABLE [Documents] DROP CONSTRAINT [FK_Documents_Cars_CarChassisNumber];
                
                IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Documents_Customers_CustomerId')
                    ALTER TABLE [Documents] DROP CONSTRAINT [FK_Documents_Customers_CustomerId];
                
                IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Documents_PowerOfAttorneyTypes_PowerOfAttorneyTypeId')
                    ALTER TABLE [Documents] DROP CONSTRAINT [FK_Documents_PowerOfAttorneyTypes_PowerOfAttorneyTypeId];
            ");

            // Drop indexes
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Documents_CustomerId' AND object_id = OBJECT_ID('Documents'))
                    DROP INDEX [IX_Documents_CustomerId] ON [Documents];
                
                IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Cars_CustomerId' AND object_id = OBJECT_ID('Cars'))
                    DROP INDEX [IX_Cars_CustomerId] ON [Cars];
            ");

            // Drop primary key
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'PK_Customers' AND object_id = OBJECT_ID('Customers'))
                    ALTER TABLE [Customers] DROP CONSTRAINT [PK_Customers];
            ");

            // Drop columns
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'CustomerId' AND object_id = OBJECT_ID('Documents'))
                    ALTER TABLE [Documents] DROP COLUMN [CustomerId];
                
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'Id' AND object_id = OBJECT_ID('Customers'))
                    ALTER TABLE [Customers] DROP COLUMN [Id];
                
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'CustomerId' AND object_id = OBJECT_ID('Cars'))
                    ALTER TABLE [Cars] DROP COLUMN [CustomerId];
            ");

            // Add back columns for rollback (simplified)
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.columns WHERE name = 'CustomerNationalCode' AND object_id = OBJECT_ID('Documents'))
                BEGIN
                    ALTER TABLE [Documents] ADD [CustomerNationalCode] NVARCHAR(10) NOT NULL DEFAULT '';
                END
                
                IF NOT EXISTS (SELECT * FROM sys.columns WHERE name = 'CarChassisNumber' AND object_id = OBJECT_ID('Customers'))
                BEGIN
                    ALTER TABLE [Customers] ADD [CarChassisNumber] NVARCHAR(450) NULL;
                END
            ");

            // Add back primary key and foreign keys
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'PK_Customers' AND object_id = OBJECT_ID('Customers'))
                BEGIN
                    ALTER TABLE [Customers] ADD CONSTRAINT [PK_Customers] PRIMARY KEY ([NationalCode]);
                END
                
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Documents_CustomerNationalCode' AND object_id = OBJECT_ID('Documents'))
                BEGIN
                    CREATE INDEX [IX_Documents_CustomerNationalCode] ON [Documents] ([CustomerNationalCode]);
                END
                
                IF NOT EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Documents_Customers_CustomerNationalCode')
                BEGIN
                    ALTER TABLE [Documents] ADD CONSTRAINT [FK_Documents_Customers_CustomerNationalCode] 
                    FOREIGN KEY ([CustomerNationalCode]) REFERENCES [Customers] ([NationalCode]) ON DELETE CASCADE;
                END
            ");
        }
    }
}