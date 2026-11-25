using Microsoft.AspNetCore.Identity;
using CarShowroom.Models;
using CarShowroom.Helpers;
using Microsoft.EntityFrameworkCore;

namespace CarShowroom.Data
{
    /// <summary>
    /// Runs migrations, seeds roles and the default admin (jahankhodro),
    /// and backfills SoldAt / CustomerCar on smaller databases.
    /// </summary>
    public static class DbInitializer
    {
        public static async Task InitializeAsync(IServiceProvider serviceProvider)
        {
            using var scope = serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

            var pending = await context.Database.GetPendingMigrationsAsync();
            if (pending.Any())
                await context.Database.MigrateAsync();

            foreach (var roleName in AppRoles.All)
            {
                if (!await roleManager.RoleExistsAsync(roleName))
                    await roleManager.CreateAsync(new IdentityRole(roleName));
            }

            // Keep existing admin credentials unchanged (jahankhodro / 4070)
            var adminUserName = "jahankhodro";
            var adminUser = await userManager.FindByNameAsync(adminUserName);
            if (adminUser == null)
            {
                adminUser = new ApplicationUser
                {
                    UserName = adminUserName,
                    Email = "jahan@carshowroom.com",
                    EmailConfirmed = true
                };

                var createResult = await userManager.CreateAsync(adminUser, "4070");
                if (createResult.Succeeded)
                {
                    await userManager.AddToRoleAsync(adminUser, AppRoles.Admin);
                }
                else
                {
                    var errors = string.Join(", ", createResult.Errors.Select(e => e.Description));
                    throw new Exception($"Failed to create user '{adminUserName}': {errors}");
                }
            }
            else if (!await userManager.IsInRoleAsync(adminUser, AppRoles.Admin))
            {
                await userManager.AddToRoleAsync(adminUser, AppRoles.Admin);
            }

            if (!await context.CarPositions.AsNoTracking().AnyAsync())
            {
                context.CarPositions.AddRange(
                    new CarPosition { Name = "پارکینگ" },
                    new CarPosition { Name = "خروج از پارکینگ" }
                );
            }

            if (!await context.PowerOfAttorneyTypes.AsNoTracking().AnyAsync())
            {
                context.PowerOfAttorneyTypes.AddRange(
                    new PowerOfAttorneyType { Name = "وکالت کاری" },
                    new PowerOfAttorneyType { Name = "وکالت قطعی" }
                );
            }

            await context.SaveChangesAsync();
            await EnsureSpeedIndexesAsync(context);
            // No demo/bulk seed on startup — production data lives only in the database.
        }

        /// <summary>Idempotent indexes for common list/search columns (safe if already present).</summary>
        private static async Task EnsureSpeedIndexesAsync(ApplicationDbContext context)
        {
            var sql = @"
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Cars_Owner' AND object_id = OBJECT_ID(N'Cars'))
    CREATE INDEX IX_Cars_Owner ON Cars(Owner);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Cars_LicensePlate' AND object_id = OBJECT_ID(N'Cars'))
    CREATE INDEX IX_Cars_LicensePlate ON Cars(LicensePlate);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Cars_Name' AND object_id = OBJECT_ID(N'Cars'))
    CREATE INDEX IX_Cars_Name ON Cars(Name);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Cars_CarPositionId_CreateAt' AND object_id = OBJECT_ID(N'Cars'))
    CREATE INDEX IX_Cars_CarPositionId_CreateAt ON Cars(CarPositionId, CreateAt DESC);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Cars_Parked_List' AND object_id = OBJECT_ID(N'Cars'))
    CREATE INDEX IX_Cars_Parked_List ON Cars(CarPositionId, CreateAt DESC, ChassisNumber DESC)
        INCLUDE (Name, LicensePlate, Model, Color, Owner, EntryDate);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Documents_CustomerId' AND object_id = OBJECT_ID(N'Documents'))
    CREATE INDEX IX_Documents_CustomerId ON Documents(CustomerId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Documents_CarChassisNumber' AND object_id = OBJECT_ID(N'Documents'))
    CREATE INDEX IX_Documents_CarChassisNumber ON Documents(CarChassisNumber);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Documents_Id_Desc' AND object_id = OBJECT_ID(N'Documents'))
    CREATE INDEX IX_Documents_Id_Desc ON Documents(Id DESC);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Documents_DocumentSigningDate' AND object_id = OBJECT_ID(N'Documents'))
    CREATE INDEX IX_Documents_DocumentSigningDate ON Documents(DocumentSigningDate);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Cars_CarPositionId_EntryDate' AND object_id = OBJECT_ID(N'Cars'))
    CREATE INDEX IX_Cars_CarPositionId_EntryDate ON Cars(CarPositionId, EntryDate);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Cars_SoldAt_Position' AND object_id = OBJECT_ID(N'Cars'))
    CREATE INDEX IX_Cars_SoldAt_Position ON Cars(SoldAt, CarPositionId) WHERE SoldAt IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Customers_Type_CreateAt' AND object_id = OBJECT_ID(N'Customers'))
    CREATE INDEX IX_Customers_Type_CreateAt ON Customers(Type, CreateAt);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Customers_CreateAt' AND object_id = OBJECT_ID(N'Customers'))
    CREATE INDEX IX_Customers_CreateAt ON Customers(CreateAt DESC);
-- Keyset list page: CreateAt has many duplicates on large seeds; Id tie-break must be in the index.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Customers_CreateAt_Id' AND object_id = OBJECT_ID(N'Customers'))
    CREATE INDEX IX_Customers_CreateAt_Id ON Customers(CreateAt DESC, Id DESC);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Customers_FirstName' AND object_id = OBJECT_ID(N'Customers'))
    CREATE INDEX IX_Customers_FirstName ON Customers(FirstName);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Customers_LastName' AND object_id = OBJECT_ID(N'Customers'))
    CREATE INDEX IX_Customers_LastName ON Customers(LastName);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Customers_PhoneNumber' AND object_id = OBJECT_ID(N'Customers'))
    CREATE INDEX IX_Customers_PhoneNumber ON Customers(PhoneNumber);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Customers_LandlinePhone' AND object_id = OBJECT_ID(N'Customers'))
    CREATE INDEX IX_Customers_LandlinePhone ON Customers(LandlinePhone);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CustomerCars_Chassis' AND object_id = OBJECT_ID(N'CustomerCars'))
    CREATE INDEX IX_CustomerCars_Chassis ON CustomerCars(CarChassisNumber);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Notes_Due_Completed' AND object_id = OBJECT_ID(N'Notes'))
    CREATE INDEX IX_Notes_Due_Completed ON Notes(IsCompleted, DueDateTime);
";
            await context.Database.ExecuteSqlRawAsync(sql);
        }

        /// <summary>
        /// Extra filtered indexes for dashboard/recent lists. Safe to run after the app is listening
        /// so a multi-million CREATE INDEX does not block login.
        /// </summary>
        public static async Task EnsureScaleIndexesBackgroundAsync(IServiceProvider serviceProvider)
        {
            using var scope = serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var logger = scope.ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger("DbInitializer");
            try
            {
                var sql = @"
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Cars_CreateAt_NotNull' AND object_id = OBJECT_ID(N'Cars'))
    CREATE INDEX IX_Cars_CreateAt_NotNull ON Cars(CreateAt DESC)
        WHERE CreateAt IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Cars_SoldAt_NotNull' AND object_id = OBJECT_ID(N'Cars'))
    CREATE INDEX IX_Cars_SoldAt_NotNull ON Cars(SoldAt DESC)
        WHERE SoldAt IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Documents_CreateAt_NotNull' AND object_id = OBJECT_ID(N'Documents'))
    CREATE INDEX IX_Documents_CreateAt_NotNull ON Documents(CreateAt DESC)
        WHERE CreateAt IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Cars_Position_SoldAt' AND object_id = OBJECT_ID(N'Cars'))
    CREATE INDEX IX_Cars_Position_SoldAt ON Cars(CarPositionId, SoldAt)
        WHERE CarPositionId = 2 AND SoldAt IS NOT NULL;
";
                await context.Database.ExecuteSqlRawAsync(sql);
                logger?.LogInformation("Scale indexes ensured");
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Background scale-index ensure failed");
            }
        }

        /// <summary>
        /// Optional maintenance that can run after the site is already listening.
        /// Skipped on very large databases.
        /// </summary>
        public static async Task BackfillAsync(IServiceProvider serviceProvider)
        {
            using var scope = serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var logger = scope.ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger("DbInitializer");

            try
            {
                // Avoid COUNT(*) on multi-million Cars — partition metadata is enough to skip.
                var carCount = await DbScaleHints.GetApproxCarCountAsync(context);
                if (carCount > 20_000)
                    return;

                await context.Cars
                    .Where(c => c.CarPositionId == 2 && c.SoldAt == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(
                        c => c.SoldAt,
                        c => c.UpdateAt ?? c.CreateAt ?? DateTime.Now));

                await CustomerCarHelper.SyncLegacyRelationsAsync(context);
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Background DB backfill failed");
            }
        }
    }
}
