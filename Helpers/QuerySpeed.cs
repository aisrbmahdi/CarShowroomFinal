using CarShowroom.Data;
using CarShowroom.Models;
using Microsoft.EntityFrameworkCore;

namespace CarShowroom.Helpers
{
    /// <summary>
    /// Query-shape helpers that preserve the same result sets while enabling better SQL plans.
    /// </summary>
    public static class QuerySpeed
    {
        /// <summary>
        /// Same matches as <c>d.Customer.NationalCode.StartsWith(prefix)</c>, via CustomerId semi-join.
        /// </summary>
        public static IQueryable<Document> WhereCustomerNationalStartsWith(
            this IQueryable<Document> documents,
            IQueryable<Customer> customers,
            string nationalPrefix)
        {
            var customerIds = customers
                .Where(c => c.NationalCode.StartsWith(nationalPrefix))
                .Select(c => c.Id);
            return documents.Where(d => customerIds.Contains(d.CustomerId));
        }

        /// <summary>
        /// Same matches as FirstName OR LastName prefix — UNION of index seeks instead of OR scan.
        /// </summary>
        public static IQueryable<Customer> WhereNameStartsWith(this IQueryable<Customer> customers, string name)
        {
            return customers.Where(c => c.FirstName.StartsWith(name))
                .Union(customers.Where(c => c.LastName.StartsWith(name)));
        }

        /// <summary>
        /// Same matches as PhoneNumber OR LandlinePhone prefix — UNION of index seeks.
        /// </summary>
        public static IQueryable<Customer> WherePhoneStartsWith(this IQueryable<Customer> customers, string phone)
        {
            return customers.Where(c => c.PhoneNumber.StartsWith(phone))
                .Union(customers.Where(c => c.LandlinePhone != null && c.LandlinePhone.StartsWith(phone)));
        }

        /// <summary>
        /// Cars linked to customers whose national code starts with <paramref name="term"/>
        /// (CustomerCars link or Car.CustomerId) — same set as navigation Any/OR.
        /// </summary>
        public static IQueryable<Car> WhereLinkedNationalStartsWith(
            this IQueryable<Car> cars,
            ApplicationDbContext db,
            string term)
        {
            var matchingCustomerIds = db.Customers.AsNoTracking()
                .Where(c => c.NationalCode.StartsWith(term))
                .Select(c => c.Id);

            var linkedChassis = db.CustomerCars.AsNoTracking()
                .Where(cc => matchingCustomerIds.Contains(cc.CustomerId))
                .Select(cc => cc.CarChassisNumber);

            return cars.Where(c =>
                linkedChassis.Contains(c.ChassisNumber) ||
                (c.CustomerId != null && matchingCustomerIds.Contains(c.CustomerId.Value)));
        }
    }
}
