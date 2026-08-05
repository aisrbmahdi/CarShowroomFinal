using Microsoft.AspNetCore.Identity;
using CarShowroom.Models;
using CarShowroom.Helpers;
using Microsoft.EntityFrameworkCore;

namespace CarShowroom.Data
{
    public static class DbInitializer
    {
        public static async Task InitializeAsync(IServiceProvider serviceProvider)
        {
            using var scope = serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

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

            // Assign default User role to any account without a role
            var allUsers = userManager.Users.ToList();
            foreach (var user in allUsers)
            {
                var roles = await userManager.GetRolesAsync(user);
                if (!roles.Any())
                    await userManager.AddToRoleAsync(user, AppRoles.User);
            }

            if (!context.CarPositions.Any())
            {
                context.CarPositions.AddRange(
                    new CarPosition { Name = "پارکینگ" },
                    new CarPosition { Name = "خروج از پارکینگ" }
                );
            }

            // Align with HasData seed names
            if (!context.PowerOfAttorneyTypes.Any())
            {
                context.PowerOfAttorneyTypes.AddRange(
                    new PowerOfAttorneyType { Name = "وکالت رسمی" },
                    new PowerOfAttorneyType { Name = "وکالت قطعی" }
                );
            }

            await context.SaveChangesAsync();

            // Skip heavy maintenance on large databases (e.g. after bulk seed)
            var carCount = await context.Cars.CountAsync();
            if (carCount > 20_000)
                return;

            // Backfill SoldAt for cars already marked as left parking
            await context.Cars
                .Where(c => c.CarPositionId == 2 && c.SoldAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(
                    c => c.SoldAt,
                    c => c.UpdateAt ?? c.CreateAt ?? DateTime.Now));

            // Ensure legacy Customer↔Car links exist in CustomerCars
            await CustomerCarHelper.SyncLegacyRelationsAsync(context);
        }
    }
}
