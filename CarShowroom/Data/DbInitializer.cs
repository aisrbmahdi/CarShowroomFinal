using Microsoft.AspNetCore.Identity;
using CarShowroom.Models;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading.Tasks;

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

            // Apply all migrations (including Identity)
            await context.Database.MigrateAsync();

            // 1. Create roles
            string[] roleNames = { "Admin", "Manager", "User" };
            foreach (var roleName in roleNames)
            {
                if (!await roleManager.RoleExistsAsync(roleName))
                    await roleManager.CreateAsync(new IdentityRole(roleName));
            }

            // 2. Create the admin user with English username
            var adminUserName = "jahankhodro";   // ✅ English letters only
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
                    await userManager.AddToRoleAsync(adminUser, "Admin");
                }
                else
                {
                    var errors = string.Join(", ", createResult.Errors.Select(e => e.Description));
                    throw new Exception($"Failed to create user '{adminUserName}': {errors}");
                }
            }
            else
            {
                if (!await userManager.IsInRoleAsync(adminUser, "Admin"))
                    await userManager.AddToRoleAsync(adminUser, "Admin");
            }

            // 3. Seed CarPositions if empty
            if (!context.CarPositions.Any())
            {
                context.CarPositions.AddRange(
                    new CarPosition { Name = "پارکینگ" },
                    new CarPosition { Name = "خروج از پارکینگ" }
                );
            }

            // 4. Seed PowerOfAttorneyTypes if empty
            if (!context.PowerOfAttorneyTypes.Any())
            {
                context.PowerOfAttorneyTypes.AddRange(
                    new PowerOfAttorneyType { Name = "وکالت کاری" },
                    new PowerOfAttorneyType { Name = "وکالت قطعی" }
                );
            }

            await context.SaveChangesAsync();
        }
    }
}