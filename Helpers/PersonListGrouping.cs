using CarShowroom.Models;
using Microsoft.EntityFrameworkCore;

namespace CarShowroom.Helpers
{
    /// <summary>
    /// Builds list cards with a cheap COUNT for multi-item badges.
    /// Full siblings are loaded later via AJAX when the user expands a card.
    /// </summary>
    public static class PersonListGrouping
    {
        public const int MaxPerPerson = 8;

        public static async Task<List<DocumentPersonGroup>> BuildDocumentGroupsAsync(
            IReadOnlyList<Document> pageDocs,
            IQueryable<Document> filteredDocs,
            IQueryable<Customer> customers)
        {
            var nationalKeys = pageDocs
                .Select(d => NormalizeNational(d.Customer?.NationalCode))
                .Where(n => n.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (nationalKeys.Count > 0)
            {
                // Semi-join via CustomerId — same NationalCode group totals, cheaper plan.
                var matchingCustomers = customers
                    .Where(c => nationalKeys.Contains(c.NationalCode))
                    .Select(c => new { c.Id, c.NationalCode });

                var rows = await (
                    from d in filteredDocs
                    join c in matchingCustomers on d.CustomerId equals c.Id
                    group d by c.NationalCode into g
                    select new { NationalCode = g.Key, Count = g.Count() }
                ).ToListAsync();

                foreach (var row in rows)
                {
                    var key = NormalizeNational(row.NationalCode);
                    if (key.Length == 0) continue;
                    counts[key] = row.Count;
                }
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var groups = new List<DocumentPersonGroup>();

            foreach (var doc in pageDocs)
            {
                var national = NormalizeNational(doc.Customer?.NationalCode);
                var key = national.Length > 0 ? "nc:" + national : "doc:" + doc.Id;
                if (!seen.Add(key))
                    continue;

                var total = 1;
                if (national.Length > 0 && counts.TryGetValue(national, out var c) && c > 0)
                    total = c;

                groups.Add(new DocumentPersonGroup
                {
                    Key = key,
                    NationalCode = string.IsNullOrWhiteSpace(doc.Customer?.NationalCode)
                        ? "—"
                        : doc.Customer!.NationalCode,
                    CustomerName = doc.Customer == null ? "—" : doc.Customer.FullName,
                    Primary = doc,
                    TotalCount = total
                });
            }

            return groups;
        }

        public static async Task<List<CustomerPersonGroup>> BuildCustomerGroupsAsync(
            IReadOnlyList<Customer> pageCustomers,
            IQueryable<Customer> filteredCustomers)
        {
            var nationalKeys = pageCustomers
                .Select(c => NormalizeNational(c.NationalCode))
                .Where(n => n.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (nationalKeys.Count > 0)
            {
                var rows = await filteredCustomers
                    .AsNoTracking()
                    .Where(c => nationalKeys.Contains(c.NationalCode))
                    .GroupBy(c => c.NationalCode)
                    .Select(g => new { NationalCode = g.Key, Count = g.Count() })
                    .ToListAsync();

                foreach (var row in rows)
                {
                    var key = NormalizeNational(row.NationalCode);
                    if (key.Length == 0) continue;
                    counts[key] = row.Count;
                }
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var groups = new List<CustomerPersonGroup>();

            foreach (var customer in pageCustomers)
            {
                var national = NormalizeNational(customer.NationalCode);
                var key = national.Length > 0 ? "nc:" + national : "cust:" + customer.Id;
                if (!seen.Add(key))
                    continue;

                var total = 1;
                if (national.Length > 0 && counts.TryGetValue(national, out var c) && c > 0)
                    total = c;

                groups.Add(new CustomerPersonGroup
                {
                    Key = key,
                    NationalCode = string.IsNullOrWhiteSpace(customer.NationalCode)
                        ? "—"
                        : customer.NationalCode.Trim(),
                    CustomerName = $"{customer.FirstName} {customer.LastName}".Trim(),
                    Primary = customer,
                    TotalCount = total
                });
            }

            return groups;
        }

        private static string NormalizeNational(string? national)
            => string.IsNullOrWhiteSpace(national) ? string.Empty : national.Trim();
    }
}
