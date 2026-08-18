using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarShowroom.Migrations
{
    /// <inheritdoc />
    public partial class ChangeCustomerChasisNumber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ============================================
            // STEP 1: Safely drop all foreign keys
            // ============================================

            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Documents_Customers_CustomerNationalCode')
                BEGIN
                    ALTER TABLE [Documents] DROP CONSTRAINT [FK_Documents_Customers_CustomerNationalCode];
                END
            ");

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

            // ============================================
            // STEP 2: Drop indexes (including IX_Documents_CarChassisNumber)
            // ============================================

            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Documents_CustomerNationalCode' AND object_id = OBJECT_ID('Documents'))
                    DROP INDEX [IX_Documents_CustomerNationalCode] ON [Documents];
                
                IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Cars_CustomerId' AND object_id = OBJECT_ID('Cars'))
                    DROP INDEX [IX_Cars_CustomerId] ON [Cars];
                
                IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Customers_CarChassisNumber' AND object_id = OBJECT_ID('Customers'))
                    DROP INDEX [IX_Customers_CarChassisNumber] ON [Customers];
                
                -- Drop the index on Documents.CarChassisNumber before altering the column
                IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Documents_CarChassisNumber' AND object_id = OBJECT_ID('Documents'))
                    DROP INDEX [IX_Documents_CarChassisNumber] ON [Documents];
            ");

            // ============================================
            // STEP 3: Drop primary key on Cars if needed
            // ============================================

            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'PK_Cars' AND object_id = OBJECT_ID('Cars'))
                BEGIN
                    ALTER TABLE [Cars] DROP CONSTRAINT [PK_Cars];
                END
            ");

            // ============================================
            // STEP 4: Drop columns that shouldn't exist
            // ============================================

            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'CustomerNationalCode' AND object_id = OBJECT_ID('Documents'))
                BEGIN
                    ALTER TABLE [Documents] DROP COLUMN [CustomerNationalCode];
                END
            ");

            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'Address' AND object_id = OBJECT_ID('Customers'))
                BEGIN
                    ALTER TABLE [Customers] DROP COLUMN [Address];
                END
            ");

            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'CustomerId' AND object_id = OBJECT_ID('Cars'))
                BEGIN
                    ALTER TABLE [Cars] DROP COLUMN [CustomerId];
                END
            ");

            // ============================================
            // STEP 5: Add columns
            // ============================================

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.columns WHERE name = 'CarChassisNumber' AND object_id = OBJECT_ID('Customers'))
                BEGIN
                    ALTER TABLE [Customers] ADD [CarChassisNumber] NVARCHAR(50) NULL;
                END
            ");

            // ============================================
            // STEP 6: Alter column types
            // ============================================

            // Alter Cars columns
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'ChassisNumber' AND object_id = OBJECT_ID('Cars'))
                BEGIN
                    ALTER TABLE [Cars] ALTER COLUMN [ChassisNumber] NVARCHAR(50) NOT NULL;
                END
            ");

            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'Name' AND object_id = OBJECT_ID('Cars'))
                BEGIN
                    ALTER TABLE [Cars] ALTER COLUMN [Name] NVARCHAR(100) NOT NULL;
                END
            ");

            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'LicensePlate' AND object_id = OBJECT_ID('Cars'))
                BEGIN
                    ALTER TABLE [Cars] ALTER COLUMN [LicensePlate] NVARCHAR(50) NULL;
                END
            ");

            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'Model' AND object_id = OBJECT_ID('Cars'))
                BEGIN
                    ALTER TABLE [Cars] ALTER COLUMN [Model] NVARCHAR(10) NULL;
                END
            ");

            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'Color' AND object_id = OBJECT_ID('Cars'))
                BEGIN
                    ALTER TABLE [Cars] ALTER COLUMN [Color] NVARCHAR(30) NULL;
                END
            ");

            // Drop default constraint on Owner before altering
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'Owner' AND object_id = OBJECT_ID('Cars'))
                BEGIN
                    DECLARE @defaultConstraintName sysname;
                    SELECT @defaultConstraintName = d.name
                    FROM sys.default_constraints d
                    INNER JOIN sys.columns c ON d.parent_column_id = c.column_id AND d.parent_object_id = c.object_id
                    WHERE c.object_id = OBJECT_ID('Cars') AND c.name = 'Owner';
                    IF @defaultConstraintName IS NOT NULL
                        EXEC('ALTER TABLE [Cars] DROP CONSTRAINT ' + @defaultConstraintName);
                    
                    ALTER TABLE [Cars] ALTER COLUMN [Owner] NVARCHAR(100) NULL;
                END
            ");

            // Alter Documents.CarChassisNumber (index dropped, so it succeeds)
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'CarChassisNumber' AND object_id = OBJECT_ID('Documents'))
                BEGIN
                    ALTER TABLE [Documents] ALTER COLUMN [CarChassisNumber] NVARCHAR(50) NULL;
                END
            ");

            // Alter Customers columns
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'FirstName' AND object_id = OBJECT_ID('Customers'))
                BEGIN
                    ALTER TABLE [Customers] ALTER COLUMN [FirstName] NVARCHAR(50) NOT NULL;
                END
            ");

            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'LastName' AND object_id = OBJECT_ID('Customers'))
                BEGIN
                    ALTER TABLE [Customers] ALTER COLUMN [LastName] NVARCHAR(50) NOT NULL;
                END
            ");

            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'PhoneNumber' AND object_id = OBJECT_ID('Customers'))
                BEGIN
                    ALTER TABLE [Customers] ALTER COLUMN [PhoneNumber] NVARCHAR(11) NOT NULL;
                END
            ");

            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'LandlinePhone' AND object_id = OBJECT_ID('Customers'))
                BEGIN
                    ALTER TABLE [Customers] ALTER COLUMN [LandlinePhone] NVARCHAR(11) NULL;
                END
            ");

            // Alter other tables
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'Name' AND object_id = OBJECT_ID('Agents'))
                BEGIN
                    ALTER TABLE [Agents] ALTER COLUMN [Name] NVARCHAR(450) NOT NULL;
                END
            ");

            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'Name' AND object_id = OBJECT_ID('CarPositions'))
                BEGIN
                    ALTER TABLE [CarPositions] ALTER COLUMN [Name] NVARCHAR(450) NOT NULL;
                END
            ");

            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'Name' AND object_id = OBJECT_ID('PowerOfAttorneyTypes'))
                BEGIN
                    ALTER TABLE [PowerOfAttorneyTypes] ALTER COLUMN [Name] NVARCHAR(450) NOT NULL;
                END
            ");

            // ============================================
            // STEP 7: Recreate primary key
            // ============================================

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'PK_Cars' AND object_id = OBJECT_ID('Cars'))
                BEGIN
                    ALTER TABLE [Cars] ADD CONSTRAINT [PK_Cars] PRIMARY KEY ([ChassisNumber]);
                END
            ");

            // ============================================
            // STEP 8: Create unique indexes
            // ============================================

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Agents_Name' AND object_id = OBJECT_ID('Agents'))
                BEGIN
                    CREATE UNIQUE INDEX [IX_Agents_Name] ON [Agents] ([Name]);
                END
            ");

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_CarPositions_Name' AND object_id = OBJECT_ID('CarPositions'))
                BEGIN
                    CREATE UNIQUE INDEX [IX_CarPositions_Name] ON [CarPositions] ([Name]);
                END
            ");

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_PowerOfAttorneyTypes_Name' AND object_id = OBJECT_ID('PowerOfAttorneyTypes'))
                BEGIN
                    CREATE UNIQUE INDEX [IX_PowerOfAttorneyTypes_Name] ON [PowerOfAttorneyTypes] ([Name]);
                END
            ");

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Customers_NationalCode' AND object_id = OBJECT_ID('Customers'))
                BEGIN
                    CREATE UNIQUE INDEX [IX_Customers_NationalCode] ON [Customers] ([NationalCode]);
                END
            ");

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Customers_CarChassisNumber' AND object_id = OBJECT_ID('Customers'))
                BEGIN
                    CREATE UNIQUE INDEX [IX_Customers_CarChassisNumber] ON [Customers] ([CarChassisNumber]) WHERE [CarChassisNumber] IS NOT NULL;
                END
            ");

            // ============================================
            // STEP 9: Recreate foreign keys (NO ACTION instead of RESTRICT)
            // ============================================

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Cars_Agents_AgentId')
                BEGIN
                    ALTER TABLE [Cars] ADD CONSTRAINT [FK_Cars_Agents_AgentId] 
                    FOREIGN KEY ([AgentId]) REFERENCES [Agents] ([Id]) ON DELETE SET NULL;
                END
            ");

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Cars_CarPositions_CarPositionId')
                BEGIN
                    ALTER TABLE [Cars] ADD CONSTRAINT [FK_Cars_CarPositions_CarPositionId] 
                    FOREIGN KEY ([CarPositionId]) REFERENCES [CarPositions] ([Id]) ON DELETE SET NULL;
                END
            ");

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Customers_Cars_CarChassisNumber')
                BEGIN
                    ALTER TABLE [Customers] ADD CONSTRAINT [FK_Customers_Cars_CarChassisNumber] 
                    FOREIGN KEY ([CarChassisNumber]) REFERENCES [Cars] ([ChassisNumber]) ON DELETE SET NULL;
                END
            ");

            // Changed RESTRICT to NO ACTION
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Documents_Cars_CarChassisNumber')
                BEGIN
                    ALTER TABLE [Documents] ADD CONSTRAINT [FK_Documents_Cars_CarChassisNumber] 
                    FOREIGN KEY ([CarChassisNumber]) REFERENCES [Cars] ([ChassisNumber]) ON DELETE NO ACTION;
                END
            ");

            // Changed RESTRICT to NO ACTION
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Documents_Customers_CustomerId')
                BEGIN
                    ALTER TABLE [Documents] ADD CONSTRAINT [FK_Documents_Customers_CustomerId] 
                    FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION;
                END
            ");

            // Changed RESTRICT to NO ACTION
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Documents_PowerOfAttorneyTypes_PowerOfAttorneyTypeId')
                BEGIN
                    ALTER TABLE [Documents] ADD CONSTRAINT [FK_Documents_PowerOfAttorneyTypes_PowerOfAttorneyTypeId] 
                    FOREIGN KEY ([PowerOfAttorneyTypeId]) REFERENCES [PowerOfAttorneyTypes] ([Id]) ON DELETE NO ACTION;
                END
            ");

            // ============================================
            // STEP 10: Recreate the index on Documents.CarChassisNumber
            // ============================================

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Documents_CarChassisNumber' AND object_id = OBJECT_ID('Documents'))
                BEGIN
                    CREATE INDEX [IX_Documents_CarChassisNumber] ON [Documents] ([CarChassisNumber]);
                END
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Reverse the changes
            migrationBuilder.Sql(@"
                -- Drop the index we added
                IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Documents_CarChassisNumber' AND object_id = OBJECT_ID('Documents'))
                    DROP INDEX [IX_Documents_CarChassisNumber] ON [Documents];

                -- Drop foreign keys
                IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Cars_Agents_AgentId')
                    ALTER TABLE [Cars] DROP CONSTRAINT [FK_Cars_Agents_AgentId];
                
                IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Cars_CarPositions_CarPositionId')
                    ALTER TABLE [Cars] DROP CONSTRAINT [FK_Cars_CarPositions_CarPositionId];
                
                IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Customers_Cars_CarChassisNumber')
                    ALTER TABLE [Customers] DROP CONSTRAINT [FK_Customers_Cars_CarChassisNumber];
                
                IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Documents_Cars_CarChassisNumber')
                    ALTER TABLE [Documents] DROP CONSTRAINT [FK_Documents_Cars_CarChassisNumber];
                
                IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Documents_Customers_CustomerId')
                    ALTER TABLE [Documents] DROP CONSTRAINT [FK_Documents_Customers_CustomerId];
                
                IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Documents_PowerOfAttorneyTypes_PowerOfAttorneyTypeId')
                    ALTER TABLE [Documents] DROP CONSTRAINT [FK_Documents_PowerOfAttorneyTypes_PowerOfAttorneyTypeId];

                -- Drop indexes
                IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Agents_Name' AND object_id = OBJECT_ID('Agents'))
                    DROP INDEX [IX_Agents_Name] ON [Agents];
                
                IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_CarPositions_Name' AND object_id = OBJECT_ID('CarPositions'))
                    DROP INDEX [IX_CarPositions_Name] ON [CarPositions];
                
                IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_PowerOfAttorneyTypes_Name' AND object_id = OBJECT_ID('PowerOfAttorneyTypes'))
                    DROP INDEX [IX_PowerOfAttorneyTypes_Name] ON [PowerOfAttorneyTypes];
                
                IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Customers_NationalCode' AND object_id = OBJECT_ID('Customers'))
                    DROP INDEX [IX_Customers_NationalCode] ON [Customers];
                
                IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Customers_CarChassisNumber' AND object_id = OBJECT_ID('Customers'))
                    DROP INDEX [IX_Customers_CarChassisNumber] ON [Customers];

                -- Drop primary key
                IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'PK_Cars' AND object_id = OBJECT_ID('Cars'))
                BEGIN
                    ALTER TABLE [Cars] DROP CONSTRAINT [PK_Cars];
                END

                -- Drop CarChassisNumber from Customers
                IF EXISTS (SELECT * FROM sys.columns WHERE name = 'CarChassisNumber' AND object_id = OBJECT_ID('Customers'))
                BEGIN
                    ALTER TABLE [Customers] DROP COLUMN [CarChassisNumber];
                END
            ");
        }
    }
}