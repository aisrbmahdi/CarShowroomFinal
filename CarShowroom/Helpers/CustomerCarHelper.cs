using CarShowroom.Data;
using CarShowroom.Models;
using Microsoft.EntityFrameworkCore;

namespace CarShowroom.Helpers
{
    /// <summary>
    /// Centralizes Customer↔Car ownership checks using CustomerCar (primary)
    /// with fallback to the legacy one-to-one fields.
    /// </summary>
    public static class CustomerCarHelper
    {
        public static async Task<bool> CustomerOwnsCarAsync(
            ApplicationDbContext context,
            int customerId,
            string chassisNumber)
        {
            if (string.IsNullOrWhiteSpace(chassisNumber) || customerId <= 0)
                return false;

            if (await context.CustomerCars.AnyAsync(cc =>
                    cc.CustomerId == customerId &&
                    cc.CarChassisNumber == chassisNumber))
                return true;

            return await context.Customers.AnyAsync(c =>
                c.Id == customerId && c.CarChassisNumber == chassisNumber);
        }

        public static async Task<bool> NationalCodeOwnsCarAsync(
            ApplicationDbContext context,
            string nationalCode,
            string chassisNumber)
        {
            if (string.IsNullOrWhiteSpace(nationalCode) || string.IsNullOrWhiteSpace(chassisNumber))
                return false;

            var customerIds = await context.Customers
                .Where(c => c.NationalCode == nationalCode)
                .Select(c => c.Id)
                .ToListAsync();

            if (customerIds.Count == 0)
                return false;

            if (await context.CustomerCars.AnyAsync(cc =>
                    customerIds.Contains(cc.CustomerId) &&
                    cc.CarChassisNumber == chassisNumber))
                return true;

            return await context.Customers.AnyAsync(c =>
                customerIds.Contains(c.Id) && c.CarChassisNumber == chassisNumber);
        }

        public static async Task<List<string>> GetChassisNumbersForNationalCodeAsync(
            ApplicationDbContext context,
            string nationalCode)
        {
            var customers = await context.Customers
                .Where(c => c.NationalCode == nationalCode)
                .Select(c => new { c.Id, c.CarChassisNumber })
                .ToListAsync();

            if (customers.Count == 0)
                return new List<string>();

            var ids = customers.Select(c => c.Id).ToList();
            var fromRelations = await context.CustomerCars
                .Where(cc => ids.Contains(cc.CustomerId))
                .Select(cc => cc.CarChassisNumber)
                .ToListAsync();

            var fromLegacy = customers
                .Where(c => !string.IsNullOrEmpty(c.CarChassisNumber))
                .Select(c => c.CarChassisNumber!)
                .ToList();

            return fromRelations
                .Concat(fromLegacy)
                .Distinct()
                .ToList();
        }

        public static async Task<List<string>> GetChassisNumbersForCustomerAsync(
            ApplicationDbContext context,
            int customerId)
        {
            var fromRelations = await context.CustomerCars
                .Where(cc => cc.CustomerId == customerId)
                .Select(cc => cc.CarChassisNumber)
                .ToListAsync();

            var legacy = await context.Customers
                .Where(c => c.Id == customerId && c.CarChassisNumber != null)
                .Select(c => c.CarChassisNumber!)
                .FirstOrDefaultAsync();

            if (!string.IsNullOrEmpty(legacy) && !fromRelations.Contains(legacy))
                fromRelations.Add(legacy);

            return fromRelations;
        }

        /// <summary>
        /// Backfill CustomerCar rows from legacy one-to-one links.
        /// </summary>
        public static async Task SyncLegacyRelationsAsync(ApplicationDbContext context)
        {
            var legacyCustomers = await context.Customers
                .Where(c => c.CarChassisNumber != null && c.CarChassisNumber != "")
                .ToListAsync();

            foreach (var customer in legacyCustomers)
            {
                var relationType = customer.Type == CustomerType.Buyer ? "Buyer" : "Seller";
                var exists = await context.CustomerCars.AnyAsync(cc =>
                    cc.CustomerId == customer.Id &&
                    cc.CarChassisNumber == customer.CarChassisNumber &&
                    cc.RelationType == relationType);

                if (!exists)
                {
                    var carExists = await context.Cars.AnyAsync(c =>
                        c.ChassisNumber == customer.CarChassisNumber);
                    if (!carExists)
                        continue;

                    context.CustomerCars.Add(new CustomerCar
                    {
                        CustomerId = customer.Id,
                        CarChassisNumber = customer.CarChassisNumber!,
                        RelationType = relationType,
                        AssignedAt = customer.BuyAt ?? customer.CreateAt ?? DateTime.Now
                    });
                }
            }

            await context.SaveChangesAsync();
        }
    }
}
