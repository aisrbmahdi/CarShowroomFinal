using CarShowroom.Application.Abstractions;
using CarShowroom.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CarShowroom.Helpers
{
    /// <summary>
    /// Customer↔Car ownership: CustomerCars (primary) + legacy Customer.CarChassisNumber
    /// + legacy Car.CustomerId (common in older production data).
    /// </summary>
    public static class CustomerCarHelper
    {
        public static async Task<bool> CustomerOwnsCarAsync(
            IApplicationDbContext context,
            int customerId,
            string chassisNumber)
        {
            if (string.IsNullOrWhiteSpace(chassisNumber) || customerId <= 0)
                return false;

            chassisNumber = chassisNumber.Trim();

            // 1) New many-to-many table
            if (await context.CustomerCars.AnyAsync(cc =>
                    cc.CustomerId == customerId &&
                    cc.CarChassisNumber.Trim() == chassisNumber))
                return true;

            // 2) Legacy field on Customer
            if (await context.Customers.AnyAsync(c =>
                    c.Id == customerId &&
                    c.CarChassisNumber != null &&
                    c.CarChassisNumber.Trim() == chassisNumber))
                return true;

            // 3) Legacy field on Car (often set in production, missing from CustomerCars)
            if (await context.Cars.AnyAsync(c =>
                    c.ChassisNumber.Trim() == chassisNumber && c.CustomerId == customerId))
                return true;

            return false;
        }

        /// <summary>
        /// Documents UI picks the first Customer row for a national code, but the car may
        /// be linked to another row with the same national code. Returns an owning customer
        /// id when any matching row owns the car (preferring preferredCustomerId).
        /// </summary>
        public static async Task<int?> ResolveOwningCustomerIdAsync(
            IApplicationDbContext context,
            int preferredCustomerId,
            string chassisNumber)
        {
            if (string.IsNullOrWhiteSpace(chassisNumber) || preferredCustomerId <= 0)
                return null;

            chassisNumber = chassisNumber.Trim();

            if (await CustomerOwnsCarAsync(context, preferredCustomerId, chassisNumber))
                return preferredCustomerId;

            var preferred = await context.Customers.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == preferredCustomerId);
            if (preferred == null || string.IsNullOrWhiteSpace(preferred.NationalCode))
                return null;

            var siblingIds = await context.Customers
                .Where(c => c.NationalCode == preferred.NationalCode && c.Id != preferredCustomerId)
                .Select(c => c.Id)
                .ToListAsync();

            foreach (var id in siblingIds)
            {
                if (await CustomerOwnsCarAsync(context, id, chassisNumber))
                    return id;
            }

            return null;
        }

        public static async Task<bool> NationalCodeOwnsCarAsync(
            IApplicationDbContext context,
            string nationalCode,
            string chassisNumber)
        {
            if (string.IsNullOrWhiteSpace(nationalCode) || string.IsNullOrWhiteSpace(chassisNumber))
                return false;

            chassisNumber = chassisNumber.Trim();

            var customerIds = await context.Customers
                .Where(c => c.NationalCode == nationalCode)
                .Select(c => c.Id)
                .ToListAsync();

            if (customerIds.Count == 0)
                return false;

            if (await context.CustomerCars.AnyAsync(cc =>
                    customerIds.Contains(cc.CustomerId) &&
                    cc.CarChassisNumber.Trim() == chassisNumber))
                return true;

            if (await context.Customers.AnyAsync(c =>
                    customerIds.Contains(c.Id) &&
                    c.CarChassisNumber != null &&
                    c.CarChassisNumber.Trim() == chassisNumber))
                return true;

            if (await context.Cars.AnyAsync(c =>
                    c.ChassisNumber.Trim() == chassisNumber &&
                    c.CustomerId != null &&
                    customerIds.Contains(c.CustomerId.Value)))
                return true;

            return false;
        }

        public static async Task<List<string>> GetChassisNumbersForNationalCodeAsync(
            IApplicationDbContext context,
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

            var fromLegacyCustomer = customers
                .Where(c => !string.IsNullOrEmpty(c.CarChassisNumber))
                .Select(c => c.CarChassisNumber!)
                .ToList();

            var fromLegacyCar = await context.Cars
                .Where(c => c.CustomerId != null && ids.Contains(c.CustomerId.Value))
                .Select(c => c.ChassisNumber)
                .ToListAsync();

            return fromRelations
                .Concat(fromLegacyCustomer)
                .Concat(fromLegacyCar)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct()
                .ToList();
        }

        public static async Task<List<string>> GetChassisNumbersForCustomerAsync(
            IApplicationDbContext context,
            int customerId)
        {
            var fromRelations = await context.CustomerCars
                .Where(cc => cc.CustomerId == customerId)
                .Select(cc => cc.CarChassisNumber)
                .ToListAsync();

            var legacyOnCustomer = await context.Customers
                .Where(c => c.Id == customerId && c.CarChassisNumber != null)
                .Select(c => c.CarChassisNumber!)
                .FirstOrDefaultAsync();

            if (!string.IsNullOrEmpty(legacyOnCustomer) && !fromRelations.Contains(legacyOnCustomer))
                fromRelations.Add(legacyOnCustomer);

            var fromLegacyCar = await context.Cars
                .Where(c => c.CustomerId == customerId)
                .Select(c => c.ChassisNumber)
                .ToListAsync();

            foreach (var chassis in fromLegacyCar)
            {
                if (!string.IsNullOrWhiteSpace(chassis) && !fromRelations.Contains(chassis))
                    fromRelations.Add(chassis);
            }

            return fromRelations;
        }

        /// <summary>
        /// Fast backfill of CustomerCars from legacy fields (few queries, no N+1).
        /// Safe to skip on huge DBs — ownership checks already cover legacy fields.
        /// </summary>
        public static async Task SyncLegacyRelationsAsync(IApplicationDbContext context)
        {
            var existingKeys = (await context.CustomerCars
                    .AsNoTracking()
                    .Select(cc => new { cc.CustomerId, cc.CarChassisNumber })
                    .ToListAsync())
                .Select(x => (x.CustomerId, Chassis: x.CarChassisNumber.Trim()))
                .ToHashSet();

            var validChassis = (await context.Cars
                    .AsNoTracking()
                    .Select(c => c.ChassisNumber)
                    .ToListAsync())
                .Select(c => c.Trim())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var toAdd = new List<CustomerCar>();

            var legacyCustomers = await context.Customers
                .AsNoTracking()
                .Where(c => c.CarChassisNumber != null && c.CarChassisNumber != "")
                .Select(c => new { c.Id, c.CarChassisNumber, c.Type, c.BuyAt, c.CreateAt })
                .ToListAsync();

            foreach (var customer in legacyCustomers)
            {
                var chassis = customer.CarChassisNumber!.Trim();
                if (string.IsNullOrEmpty(chassis) || !validChassis.Contains(chassis))
                    continue;
                if (!existingKeys.Add((customer.Id, chassis)))
                    continue;

                toAdd.Add(new CustomerCar
                {
                    CustomerId = customer.Id,
                    CarChassisNumber = chassis,
                    RelationType = customer.Type == CustomerType.Buyer ? "Buyer" : "Seller",
                    AssignedAt = customer.BuyAt ?? customer.CreateAt ?? DateTime.Now
                });
            }

            var legacyCars = await context.Cars
                .AsNoTracking()
                .Where(c => c.CustomerId != null)
                .Select(c => new { c.ChassisNumber, CustomerId = c.CustomerId!.Value, c.CreateAt })
                .ToListAsync();

            var customerMeta = await context.Customers
                .AsNoTracking()
                .Select(c => new { c.Id, c.Type })
                .ToDictionaryAsync(c => c.Id, c => c.Type);

            foreach (var car in legacyCars)
            {
                if (!customerMeta.TryGetValue(car.CustomerId, out var type))
                    continue;

                var chassis = car.ChassisNumber.Trim();
                if (string.IsNullOrEmpty(chassis) || !validChassis.Contains(chassis))
                    continue;
                if (!existingKeys.Add((car.CustomerId, chassis)))
                    continue;

                toAdd.Add(new CustomerCar
                {
                    CustomerId = car.CustomerId,
                    CarChassisNumber = chassis,
                    RelationType = type == CustomerType.Buyer ? "Buyer" : "Seller",
                    AssignedAt = car.CreateAt ?? DateTime.Now
                });
            }

            if (toAdd.Count == 0)
                return;

            context.CustomerCars.AddRange(toAdd);
            await context.SaveChangesAsync();
        }
    }
}
