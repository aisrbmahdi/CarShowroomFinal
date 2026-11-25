using System.Data;
using System.Diagnostics;
using CarShowroom.Helpers;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CarShowroom.Data
{
    /// <summary>
    /// High-volume SqlBulkCopy loader for stress/scale testing.
    /// Does not change business rules — only inserts realistic rows.
    /// Default mix (~12M, no notes): customers 25%, cars 35%, links 20%, documents 20%.
    /// </summary>
    public static class BulkScaleSeeder
    {
        public const long DefaultTargetRows = 12_000_000L;

        private static readonly string[] FirstNames =
        {
            "علی", "محمد", "حسین", "رضا", "امیر", "سعید", "مهدی", "احمد", "حسن", "جواد",
            "فاطمه", "زهرا", "مریم", "سارا", "نرگس", "لیلا", "مینا", "الهام", "نازنین", "شیما",
            "پارسا", "آرین", "کیان", "نیما", "پویا", "سامان", "آرمین", "سینا", "یاسین", "رادین"
        };

        private static readonly string[] LastNames =
        {
            "رضایی", "محمدی", "حسینی", "کریمی", "موسوی", "احمدی", "جعفری", "نوری", "اکبری", "صادقی",
            "قاسمی", "شریفی", "مرادی", "کاظمی", "نجفی", "حیدری", "رحیمی", "طاهری", "غفاری", "سلیمانی"
        };

        private static readonly string[] Cities =
        {
            "تهران، ولیعصر", "تهران، جردن", "کرج، مهرشهر", "اصفهان، چهارباغ",
            "شیراز، زند", "مشهد، وکیل‌آباد", "تبریز، ولیعصر", "اهواز، کیانپارس",
            "قم، امین", "رشت، گلسار", "یزد، صفائیه", "کرمان، شریعتی"
        };

        private static readonly (string Name, string Model)[] CarModels =
        {
            ("پژو ۲۰۶", "1402"), ("پژو ۲۰۷", "1403"), ("پژو پارس", "1401"),
            ("سمند LX", "1400"), ("دنا پلاس", "1403"), ("تیبا ۲", "1402"),
            ("کوییک R", "1403"), ("شاهین G", "1403"), ("ساینا S", "1402"),
            ("رانا پلاس", "1402"), ("سورن پلاس", "1403"), ("هایما S7", "1402"),
            ("جک S5", "1401"), ("چری تیگو ۷", "1403"), ("ام‌وی‌ام X22", "1402")
        };

        private static readonly string[] Colors =
            { "سفید", "مشکی", "خاکستری", "نقره‌ای", "آبی", "قرمز", "نوک‌مدادی", "بژ" };

        private static readonly string[] PlateLetters =
            { "ب", "ج", "د", "س", "ص", "ط", "ق", "ل", "م", "ن", "و", "ه", "ی" };

        private static readonly string[] NoteTitles =
        {
            "تماس با فروشنده", "پیگیری مدارک", "بررسی پلاک", "قرار ملاقات",
            "انتقال سند", "یادآوری پرداخت", "کارشناسی رنگ", "هماهنگی بیمه"
        };

        /// <summary>
        /// Inserts rows until business tables reach <paramref name="absoluteTargetRows"/> combined.
        /// Notes are never seeded unless <paramref name="includeNotes"/> is true.
        /// </summary>
        public static async Task TopUpToAsync(
            IServiceProvider services,
            long absoluteTargetRows = DefaultTargetRows,
            bool includeNotes = false)
        {
            using var scope = services.CreateScope();
            var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
            var logger = scope.ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger("BulkScaleSeeder");
            var cs = config.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("DefaultConnection missing");

            await using var conn = new SqlConnection(cs);
            await conn.OpenAsync();
            var current = await ScalarLongAsync(conn, @"
SELECT
 (SELECT COUNT_BIG(*) FROM Customers) +
 (SELECT COUNT_BIG(*) FROM Cars) +
 (SELECT COUNT_BIG(*) FROM CustomerCars) +
 (SELECT COUNT_BIG(*) FROM Documents) +
 (SELECT COUNT_BIG(*) FROM Notes);");

            var remaining = absoluteTargetRows - current;
            if (remaining <= 0)
            {
                Console.WriteLine($"Bulk top-up skipped: already at {current:N0} rows (target {absoluteTargetRows:N0}).");
                logger?.LogInformation("Bulk top-up skipped; current={Current:N0}", current);
                return;
            }

            Console.WriteLine($"Bulk top-up: current={current:N0}, adding={remaining:N0} to reach {absoluteTargetRows:N0}");
            await RunAsync(services, remaining, includeNotes);
        }

        /// <summary>
        /// Tops each major table up to <paramref name="perTableTarget"/> rows (Customers, Cars, CustomerCars, Documents).
        /// Notes are never seeded unless <paramref name="includeNotes"/> is true.
        /// </summary>
        public static async Task TopUpEachTableToAsync(
            IServiceProvider services,
            long perTableTarget = 10_000_000L,
            bool includeNotes = false)
        {
            if (perTableTarget <= 0) return;
            if (perTableTarget > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(perTableTarget), "Per-table target must fit in Int32.");

            using var scope = services.CreateScope();
            var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
            var logger = scope.ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger("BulkScaleSeeder");
            var cache = scope.ServiceProvider.GetService<IMemoryCache>();
            var cs = config.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("DefaultConnection missing");

            await using var conn = new SqlConnection(cs);
            await conn.OpenAsync();

            var currentCustomers = await ScalarLongAsync(conn, "SELECT COUNT_BIG(*) FROM Customers;");
            var currentCars = await ScalarLongAsync(conn, "SELECT COUNT_BIG(*) FROM Cars;");
            var currentLinks = await ScalarLongAsync(conn, "SELECT COUNT_BIG(*) FROM CustomerCars;");
            var currentDocs = await ScalarLongAsync(conn, "SELECT COUNT_BIG(*) FROM Documents;");
            var currentNotes = await ScalarLongAsync(conn, "SELECT COUNT_BIG(*) FROM Notes;");

            var customers = (int)Math.Max(0, perTableTarget - currentCustomers);
            var cars = (int)Math.Max(0, perTableTarget - currentCars);
            var links = (int)Math.Max(0, perTableTarget - currentLinks);
            var docs = (int)Math.Max(0, perTableTarget - currentDocs);
            var notes = includeNotes ? (int)Math.Max(0, perTableTarget - currentNotes) : 0;

            Console.WriteLine(
                $"Bulk per-table top-up to {perTableTarget:N0}: need C={customers:N0}, Cars={cars:N0}, Links={links:N0}, Docs={docs:N0}, Notes={notes:N0} " +
                $"(now C={currentCustomers:N0}, Cars={currentCars:N0}, Links={currentLinks:N0}, Docs={currentDocs:N0}, Notes={currentNotes:N0})");
            logger?.LogWarning(
                "Bulk per-table top-up to {Target:N0}: add C={C:N0} Cars={A:N0} Links={L:N0} Docs={D:N0} Notes={N:N0}",
                perTableTarget, customers, cars, links, docs, notes);

            if (customers + cars + links + docs + notes <= 0)
            {
                Console.WriteLine("Bulk per-table top-up skipped: all targets already met.");
                return;
            }

            await EnsureCapacityFileAsync(conn, logger);
            await PrepareDatabaseAsync(conn, logger);

            var sw = Stopwatch.StartNew();
            var agentIds = await LoadAgentIdsAsync(conn);
            if (agentIds.Count == 0)
            {
                await InsertDefaultAgentAsync(conn);
                agentIds = await LoadAgentIdsAsync(conn);
            }

            long customerIdStart;
            long customerIdEnd;
            if (customers > 0)
            {
                customerIdStart = await ScalarLongAsync(conn, "SELECT ISNULL(MAX(Id),0) FROM Customers;") + 1;
                Console.WriteLine("Seeding customers...");
                await BulkCustomersAsync(conn, customers, customerIdStart, logger);
                customerIdEnd = await ScalarLongAsync(conn, "SELECT ISNULL(MAX(Id),0) FROM Customers;");
            }
            else
            {
                customerIdStart = await ScalarLongAsync(conn, "SELECT ISNULL(MIN(Id),1) FROM Customers;");
                customerIdEnd = await ScalarLongAsync(conn, "SELECT ISNULL(MAX(Id),1) FROM Customers;");
            }

            // Prefer linking/documenting against newly inserted cars; fall back to full car count.
            var chassisPrefix = $"S{DateTime.UtcNow:yyMMddHHmmss}";
            var newCarCount = cars;
            if (cars > 0)
            {
                Console.WriteLine("Seeding cars...");
                await BulkCarsAsync(conn, cars, chassisPrefix, agentIds, logger);
            }

            var linkCarCount = newCarCount;
            var linkPrefix = chassisPrefix;
            if (linkCarCount <= 0)
            {
                // No new cars — invent a synthetic prefix and point links at existing chassis via a temp map batch.
                linkCarCount = (int)Math.Min(int.MaxValue, Math.Max(1, currentCars));
                linkPrefix = string.Empty;
            }

            if (links > 0)
            {
                Console.WriteLine("Seeding customer-car links...");
                if (string.IsNullOrEmpty(linkPrefix))
                    await BulkCustomerCarsFromExistingAsync(conn, links, customerIdStart, customerIdEnd, logger);
                else
                    await BulkCustomerCarsAsync(conn, links, customerIdStart, customerIdEnd, linkPrefix, linkCarCount, logger);
            }

            if (docs > 0)
            {
                Console.WriteLine("Seeding documents...");
                if (string.IsNullOrEmpty(linkPrefix) || newCarCount <= 0)
                    await BulkDocumentsFromExistingAsync(conn, docs, customerIdStart, customerIdEnd, logger);
                else
                    await BulkDocumentsAsync(conn, docs, customerIdStart, customerIdEnd, chassisPrefix, newCarCount, logger);
            }

            if (notes > 0)
            {
                Console.WriteLine("Seeding notes...");
                await BulkNotesAsync(conn, notes, logger);
            }
            else
            {
                Console.WriteLine("Skipping notes (includeNotes=false).");
            }

            await NormalizeCompactPlatesAsync(conn, logger);
            await FinalizeDatabaseAsync(conn, logger);
            sw.Stop();

            cache?.Remove("perf:dashboard-stats");
            cache?.Remove("perf:parked-cars-count");
            if (cache != null)
                DbScaleHints.InvalidateApprox(cache);

            var totals = await ReadTotalsAsync(conn);
            Console.WriteLine($"Bulk per-table seed done in {sw.Elapsed}. Totals => {totals}");
            logger?.LogWarning("Bulk per-table seed finished in {Elapsed}. {Totals}", sw.Elapsed, totals);
        }

        public static async Task RunAsync(
            IServiceProvider services,
            long targetRows = DefaultTargetRows,
            bool includeNotes = false)
        {
            using var scope = services.CreateScope();
            var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
            var logger = scope.ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger("BulkScaleSeeder");
            var cache = scope.ServiceProvider.GetService<IMemoryCache>();
            var cs = config.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("DefaultConnection missing");

            // FK-friendly mix; leftover goes to documents. Notes only when explicitly requested.
            var customers = (int)Math.Min(int.MaxValue, targetRows * 25 / 100);
            var cars = (int)Math.Min(int.MaxValue, targetRows * 35 / 100);
            var links = (int)Math.Min(int.MaxValue, targetRows * 20 / 100);
            int notes = 0;
            int docs;
            if (includeNotes)
            {
                docs = (int)Math.Min(int.MaxValue, targetRows * 18 / 100);
                notes = (int)Math.Min(int.MaxValue, targetRows - customers - cars - links - docs);
            }
            else
            {
                docs = (int)Math.Min(int.MaxValue, targetRows - customers - cars - links);
            }

            logger?.LogWarning(
                "Bulk scale seed starting: customers={C:N0}, cars={A:N0}, links={L:N0}, docs={D:N0}, notes={N:N0}",
                customers, cars, links, docs, notes);
            Console.WriteLine($"Bulk scale seed: C={customers:N0} Cars={cars:N0} Links={links:N0} Docs={docs:N0} Notes={notes:N0}");

            await using var conn = new SqlConnection(cs);
            await conn.OpenAsync();

            await EnsureCapacityFileAsync(conn, logger);
            await PrepareDatabaseAsync(conn, logger);

            var sw = Stopwatch.StartNew();
            var agentIds = await LoadAgentIdsAsync(conn);
            if (agentIds.Count == 0)
            {
                await InsertDefaultAgentAsync(conn);
                agentIds = await LoadAgentIdsAsync(conn);
            }

            var customerIdStart = await ScalarLongAsync(conn, "SELECT ISNULL(MAX(Id),0) FROM Customers;") + 1;
            Console.WriteLine("Seeding customers...");
            await BulkCustomersAsync(conn, customers, customerIdStart, logger);
            var customerIdEnd = await ScalarLongAsync(conn, "SELECT ISNULL(MAX(Id),0) FROM Customers;");

            var chassisPrefix = $"S{DateTime.UtcNow:yyMMddHHmmss}";
            Console.WriteLine("Seeding cars...");
            await BulkCarsAsync(conn, cars, chassisPrefix, agentIds, logger);

            Console.WriteLine("Seeding customer-car links...");
            await BulkCustomerCarsAsync(conn, links, customerIdStart, customerIdEnd, chassisPrefix, cars, logger);

            Console.WriteLine("Seeding documents...");
            await BulkDocumentsAsync(conn, docs, customerIdStart, customerIdEnd, chassisPrefix, cars, logger);

            if (notes > 0)
            {
                Console.WriteLine("Seeding notes...");
                await BulkNotesAsync(conn, notes, logger);
            }
            else
            {
                Console.WriteLine("Skipping notes (includeNotes=false).");
            }

            await NormalizeCompactPlatesAsync(conn, logger);
            await FinalizeDatabaseAsync(conn, logger);
            sw.Stop();

            cache?.Remove("perf:dashboard-stats");
            cache?.Remove("perf:parked-cars-count");
            if (cache != null)
                DbScaleHints.InvalidateApprox(cache);

            var totals = await ReadTotalsAsync(conn);
            Console.WriteLine($"Bulk seed done in {sw.Elapsed}. Totals => {totals}");
            logger?.LogWarning("Bulk scale seed finished in {Elapsed}. {Totals}", sw.Elapsed, totals);
        }

        /// <summary>
        /// Converts compact plates like 15ص135-15 to "15 ص 135 ایران 15" so UI parsers match Create form.
        /// </summary>
        public static async Task NormalizeCompactPlatesAsync(SqlConnection conn, ILogger? logger)
        {
            Console.WriteLine("Normalizing compact license plates...");
            long total = 0;
            while (true)
            {
                await using var cmd = conn.CreateCommand();
                cmd.CommandTimeout = 0;
                cmd.CommandText = @"
SET QUOTED_IDENTIFIER ON;
UPDATE TOP (100000) Cars
SET LicensePlate =
    SUBSTRING(LicensePlate, 1, 2) + N' ' +
    SUBSTRING(LicensePlate, 3, 1) + N' ' +
    SUBSTRING(LicensePlate, 4, 3) + N' ایران ' +
    SUBSTRING(LicensePlate, 8, 2)
WHERE LicensePlate NOT LIKE N'%ایران%'
  AND LicensePlate LIKE N'%-%'
  AND LEN(LicensePlate) = 9
  AND SUBSTRING(LicensePlate, 1, 2) LIKE N'[0-9][0-9]'
  AND SUBSTRING(LicensePlate, 4, 3) LIKE N'[0-9][0-9][0-9]'
  AND SUBSTRING(LicensePlate, 8, 2) LIKE N'[0-9][0-9]';";
                var n = await cmd.ExecuteNonQueryAsync();
                total += n;
                if (n == 0) break;
                Console.WriteLine($"  normalized plates +{n:N0} (total {total:N0})");
            }

            logger?.LogInformation("Normalized compact plates: {Count:N0}", total);
            Console.WriteLine($"Plate normalize done: {total:N0}");
        }

        private static async Task EnsureCapacityFileAsync(SqlConnection conn, ILogger? logger)
        {
            const string dir = @"D:\SQLData";
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, "CarShowroomDB1_scale.ndf");

            await using var cmd = conn.CreateCommand();
            cmd.CommandTimeout = 0;
            cmd.CommandText = $@"
IF NOT EXISTS (SELECT 1 FROM sys.database_files WHERE name = N'CarShowroomDB1_Scale')
BEGIN
    ALTER DATABASE [{conn.Database}]
    ADD FILE (
        NAME = N'CarShowroomDB1_Scale',
        FILENAME = N'{path.Replace("'", "''")}',
        SIZE = 1024MB,
        MAXSIZE = UNLIMITED,
        FILEGROWTH = 1024MB
    );
END
";
            try
            {
                await cmd.ExecuteNonQueryAsync();
                // Rely on FILEGROWTH during inserts (instant large SIZE can stall for minutes without IFI).
                Console.WriteLine($"Scale data file ready: {path}");
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Could not add D: scale file; continuing on primary filegroup");
                Console.WriteLine("Warning: could not add D:\\SQLData file — using primary filegroup. " + ex.Message);
            }
        }

        private static async Task PrepareDatabaseAsync(SqlConnection conn, ILogger? logger)
        {
            await ExecAsync(conn, @"
ALTER DATABASE CURRENT SET RECOVERY SIMPLE;
ALTER DATABASE CURRENT SET AUTO_UPDATE_STATISTICS ON;
CHECKPOINT;
");
            logger?.LogInformation("DB prepared for bulk load (SIMPLE recovery)");
        }

        private static async Task FinalizeDatabaseAsync(SqlConnection conn, ILogger? logger)
        {
            await ExecAsync(conn, @"
CHECKPOINT;
ALTER DATABASE CURRENT SET RECOVERY FULL;
");
            // Refresh stats used by the optimizer after huge inserts
            await ExecAsync(conn, @"
UPDATE STATISTICS Customers WITH FULLSCAN;
UPDATE STATISTICS Cars WITH FULLSCAN;
UPDATE STATISTICS Documents WITH FULLSCAN;
UPDATE STATISTICS CustomerCars WITH FULLSCAN;
UPDATE STATISTICS Notes WITH FULLSCAN;
");
            logger?.LogInformation("DB finalized after bulk load");
        }

        private static async Task BulkCustomersAsync(SqlConnection conn, int count, long idStartHint, ILogger? logger)
        {
            var table = new DataTable();
            table.Columns.Add("NationalCode", typeof(string));
            table.Columns.Add("FirstName", typeof(string));
            table.Columns.Add("LastName", typeof(string));
            table.Columns.Add("PhoneNumber", typeof(string));
            table.Columns.Add("LandlinePhone", typeof(string));
            table.Columns.Add("Address", typeof(string));
            table.Columns.Add("CarChassisNumber", typeof(string));
            table.Columns.Add("CreateAt", typeof(DateTime));
            table.Columns.Add("UpdateAt", typeof(DateTime));
            table.Columns.Add("BuyAt", typeof(DateTime));
            table.Columns.Add("Type", typeof(int));

            const int batch = 20_000;
            var now = DateTime.Now;
            for (int offset = 0; offset < count; offset += batch)
            {
                table.Clear();
                var n = Math.Min(batch, count - offset);
                for (int i = 0; i < n; i++)
                {
                    var seq = offset + i;
                    var seed = idStartHint + seq;
                    var isSeller = (seq & 1) == 0;
                    var created = now.AddDays(-(seq % 900)).AddHours(-(seq % 20));
                    var nc = ((seed % 9_000_000_000L) + 1_000_000_000L).ToString();
                    if (nc.Length > 10) nc = nc[^10..];
                    while (nc.Length < 10) nc = "0" + nc;

                    var row = table.NewRow();
                    row["NationalCode"] = nc;
                    row["FirstName"] = FirstNames[seq % FirstNames.Length];
                    row["LastName"] = LastNames[(seq * 3) % LastNames.Length];
                    row["PhoneNumber"] = $"09{(seq % 90) + 10}{(seq % 10000000):D7}"[..11];
                    row["LandlinePhone"] = (seq % 4 == 0) ? $"021{(seq % 10000000):D8}"[..11] : DBNull.Value;
                    row["Address"] = Cities[seq % Cities.Length] + $"، پلاک {(seq % 200) + 1}";
                    row["CarChassisNumber"] = DBNull.Value;
                    row["CreateAt"] = created;
                    row["UpdateAt"] = created.AddDays(seq % 15);
                    row["BuyAt"] = isSeller ? DBNull.Value : created.AddDays((seq % 40) + 1);
                    row["Type"] = isSeller ? 1 : 2;
                    table.Rows.Add(row);
                }

                await WriteBulkAsync(conn, "Customers", table, new[]
                {
                    "NationalCode","FirstName","LastName","PhoneNumber","LandlinePhone",
                    "Address","CarChassisNumber","CreateAt","UpdateAt","BuyAt","Type"
                });
                if ((offset / batch) % 10 == 0)
                    Console.WriteLine($"  customers {Math.Min(offset + n, count):N0}/{count:N0}");
            }

            _ = idStartHint;
            logger?.LogInformation("Customers inserted: {Count:N0}", count);
        }

        private static async Task BulkCarsAsync(
            SqlConnection conn, int count, string chassisPrefix, List<int> agentIds, ILogger? logger)
        {
            var table = new DataTable();
            table.Columns.Add("ChassisNumber", typeof(string));
            table.Columns.Add("Name", typeof(string));
            table.Columns.Add("LicensePlate", typeof(string));
            table.Columns.Add("Model", typeof(string));
            table.Columns.Add("EntryDate", typeof(DateTime));
            table.Columns.Add("Color", typeof(string));
            table.Columns.Add("Owner", typeof(string));
            table.Columns.Add("CreateAt", typeof(DateTime));
            table.Columns.Add("UpdateAt", typeof(DateTime));
            table.Columns.Add("SoldAt", typeof(DateTime));
            table.Columns.Add("CustomerId", typeof(int));
            table.Columns.Add("AgentId", typeof(int));
            table.Columns.Add("CarPositionId", typeof(int));

            const int batch = 15_000;
            var now = DateTime.Now;
            for (int offset = 0; offset < count; offset += batch)
            {
                table.Clear();
                var n = Math.Min(batch, count - offset);
                for (int i = 0; i < n; i++)
                {
                    var seq = offset + i;
                    var (name, model) = CarModels[seq % CarModels.Length];
                    var inParking = seq % 5 != 0;
                    var entry = now.AddDays(-(seq % 800)).Date.AddHours(8 + (seq % 10));
                    var owner = $"{FirstNames[seq % FirstNames.Length]} {LastNames[(seq * 5) % LastNames.Length]}";

                    var row = table.NewRow();
                    row["ChassisNumber"] = $"{chassisPrefix}{seq:D8}";
                    row["Name"] = name;
                    // Same format as Cars/Create: "52 د 689 ایران 68"
                    row["LicensePlate"] =
                        $"{10 + (seq % 89)} {PlateLetters[seq % PlateLetters.Length]} {100 + (seq % 899)} ایران {10 + (seq % 89)}";
                    row["Model"] = model;
                    row["EntryDate"] = entry;
                    row["Color"] = Colors[seq % Colors.Length];
                    row["Owner"] = owner;
                    row["CreateAt"] = entry.AddHours(1);
                    row["UpdateAt"] = entry.AddDays(seq % 20);
                    row["SoldAt"] = inParking ? DBNull.Value : entry.AddDays(5 + (seq % 80));
                    row["CustomerId"] = DBNull.Value; // avoid unique filtered index on CustomerId
                    row["AgentId"] = agentIds[seq % agentIds.Count];
                    row["CarPositionId"] = inParking ? 1 : 2;
                    table.Rows.Add(row);
                }

                await WriteBulkAsync(conn, "Cars", table, new[]
                {
                    "ChassisNumber","Name","LicensePlate","Model","EntryDate","Color","Owner",
                    "CreateAt","UpdateAt","SoldAt","CustomerId","AgentId","CarPositionId"
                });
                if ((offset / batch) % 10 == 0)
                    Console.WriteLine($"  cars {Math.Min(offset + n, count):N0}/{count:N0}");
            }

            logger?.LogInformation("Cars inserted: {Count:N0}", count);
        }

        private static async Task<List<string>> LoadChassisSampleAsync(SqlConnection conn, int take)
        {
            var list = new List<string>(Math.Min(take, 100_000));
            await using var cmd = conn.CreateCommand();
            cmd.CommandTimeout = 0;
            cmd.CommandText = $"SELECT TOP ({take}) ChassisNumber FROM Cars ORDER BY ChassisNumber;";
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
                list.Add(r.GetString(0));
            return list;
        }

        private static async Task BulkCustomerCarsFromExistingAsync(
            SqlConnection conn, int count, long custStart, long custEnd, ILogger? logger)
        {
            var chassis = await LoadChassisSampleAsync(conn, 500_000);
            if (chassis.Count == 0 || count <= 0) return;

            var table = new DataTable();
            table.Columns.Add("CustomerId", typeof(int));
            table.Columns.Add("CarChassisNumber", typeof(string));
            table.Columns.Add("RelationType", typeof(string));
            table.Columns.Add("AssignedAt", typeof(DateTime));

            const int batch = 20_000;
            var span = Math.Max(1, custEnd - custStart + 1);
            var now = DateTime.Now;

            for (int offset = 0; offset < count; offset += batch)
            {
                table.Clear();
                var n = Math.Min(batch, count - offset);
                for (int i = 0; i < n; i++)
                {
                    var seq = offset + i;
                    var row = table.NewRow();
                    row["CustomerId"] = (int)(custStart + (seq % span));
                    row["CarChassisNumber"] = chassis[seq % chassis.Count];
                    row["RelationType"] = (seq % 3 == 0) ? "Buyer" : "Seller";
                    row["AssignedAt"] = now.AddDays(-(seq % 400));
                    table.Rows.Add(row);
                }

                try
                {
                    await WriteBulkAsync(conn, "CustomerCars", table, new[]
                    {
                        "CustomerId","CarChassisNumber","RelationType","AssignedAt"
                    });
                }
                catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
                {
                    await InsertCustomerCarsIgnoreDupAsync(conn, table);
                }

                if ((offset / batch) % 10 == 0)
                    Console.WriteLine($"  links(existing) {Math.Min(offset + n, count):N0}/{count:N0}");
            }

            logger?.LogInformation("CustomerCars (existing chassis) target: {Count:N0}", count);
        }

        private static async Task BulkDocumentsFromExistingAsync(
            SqlConnection conn, int count, long custStart, long custEnd, ILogger? logger)
        {
            var chassis = await LoadChassisSampleAsync(conn, 500_000);
            if (chassis.Count == 0 || count <= 0) return;

            var table = new DataTable();
            table.Columns.Add("PowerOfAttorneyDuration", typeof(string));
            table.Columns.Add("RecipientName", typeof(string));
            table.Columns.Add("Description", typeof(string));
            table.Columns.Add("DocumentSigningDate", typeof(DateTime));
            table.Columns.Add("DocumentDeliveryDate", typeof(DateTime));
            table.Columns.Add("DocumentsSendDate", typeof(DateTime));
            table.Columns.Add("CreateAt", typeof(DateTime));
            table.Columns.Add("UpdateAt", typeof(DateTime));
            table.Columns.Add("RegisteredAt", typeof(DateTime));
            table.Columns.Add("CustomerId", typeof(int));
            table.Columns.Add("CarChassisNumber", typeof(string));
            table.Columns.Add("PowerOfAttorneyTypeId", typeof(int));

            const int batch = 15_000;
            var span = Math.Max(1, custEnd - custStart + 1);
            var now = DateTime.Now;
            var recipients = new[] { "دفترخانه ۱۲ تهران", "دفترخانه ۵ کرج", "وکیل نوری", "وکیل شریفی" };
            var durations = new[] { "۳ ماه", "۶ ماه", "۱ سال", "۲ سال" };

            for (int offset = 0; offset < count; offset += batch)
            {
                table.Clear();
                var n = Math.Min(batch, count - offset);
                for (int i = 0; i < n; i++)
                {
                    var seq = offset + i;
                    var signed = now.AddDays(-(seq % 700));
                    var row = table.NewRow();
                    row["PowerOfAttorneyDuration"] = durations[seq % durations.Length];
                    row["RecipientName"] = recipients[seq % recipients.Length];
                    row["Description"] = $"وکالت مقیاس {seq}";
                    row["DocumentSigningDate"] = signed;
                    row["DocumentDeliveryDate"] = signed.AddDays(1 + (seq % 5));
                    row["DocumentsSendDate"] = signed.AddDays(seq % 3);
                    row["CreateAt"] = signed;
                    row["UpdateAt"] = signed.AddDays(1);
                    row["RegisteredAt"] = signed.AddHours(2);
                    row["CustomerId"] = (int)(custStart + (seq % span));
                    row["CarChassisNumber"] = chassis[seq % chassis.Count];
                    row["PowerOfAttorneyTypeId"] = (seq % 2) + 1;
                    table.Rows.Add(row);
                }

                await WriteBulkAsync(conn, "Documents", table, new[]
                {
                    "PowerOfAttorneyDuration","RecipientName","Description",
                    "DocumentSigningDate","DocumentDeliveryDate","DocumentsSendDate",
                    "CreateAt","UpdateAt","RegisteredAt","CustomerId","CarChassisNumber","PowerOfAttorneyTypeId"
                });
                if ((offset / batch) % 10 == 0)
                    Console.WriteLine($"  docs(existing) {Math.Min(offset + n, count):N0}/{count:N0}");
            }

            logger?.LogInformation("Documents (existing chassis) inserted: {Count:N0}", count);
        }

        private static async Task BulkCustomerCarsAsync(
            SqlConnection conn, int count, long custStart, long custEnd,
            string chassisPrefix, int carCount, ILogger? logger)
        {
            if (count <= 0 || custEnd < custStart || carCount <= 0) return;

            var table = new DataTable();
            table.Columns.Add("CustomerId", typeof(int));
            table.Columns.Add("CarChassisNumber", typeof(string));
            table.Columns.Add("RelationType", typeof(string));
            table.Columns.Add("AssignedAt", typeof(DateTime));

            const int batch = 20_000;
            var span = Math.Max(1, custEnd - custStart + 1);
            var now = DateTime.Now;

            for (int offset = 0; offset < count; offset += batch)
            {
                table.Clear();
                var n = Math.Min(batch, count - offset);
                for (int i = 0; i < n; i++)
                {
                    var seq = offset + i;
                    var carIdx = seq % carCount;
                    var custId = (int)(custStart + (seq % span));
                    var rel = (seq % 3 == 0) ? "Buyer" : "Seller";

                    var row = table.NewRow();
                    row["CustomerId"] = custId;
                    row["CarChassisNumber"] = $"{chassisPrefix}{carIdx:D8}";
                    row["RelationType"] = rel;
                    row["AssignedAt"] = now.AddDays(-(seq % 400));
                    table.Rows.Add(row);
                }

                try
                {
                    await WriteBulkAsync(conn, "CustomerCars", table, new[]
                    {
                        "CustomerId","CarChassisNumber","RelationType","AssignedAt"
                    });
                }
                catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
                {
                    // Unique (CustomerId, Chassis, RelationType) — skip colliding batch rows via merge
                    await InsertCustomerCarsIgnoreDupAsync(conn, table);
                }

                if ((offset / batch) % 10 == 0)
                    Console.WriteLine($"  links {Math.Min(offset + n, count):N0}/{count:N0}");
            }

            logger?.LogInformation("CustomerCars target: {Count:N0}", count);
        }

        private static async Task InsertCustomerCarsIgnoreDupAsync(SqlConnection conn, DataTable table)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandTimeout = 0;
            cmd.CommandText = @"
IF OBJECT_ID('tempdb..#CcBulk') IS NOT NULL DROP TABLE #CcBulk;
CREATE TABLE #CcBulk (
  CustomerId int NOT NULL,
  CarChassisNumber nvarchar(50) NOT NULL,
  RelationType nvarchar(20) NOT NULL,
  AssignedAt datetime2 NULL
);";
            await cmd.ExecuteNonQueryAsync();

            using (var bulk = new SqlBulkCopy(conn) { DestinationTableName = "#CcBulk", BatchSize = 5000, BulkCopyTimeout = 0 })
            {
                foreach (DataColumn col in table.Columns)
                    bulk.ColumnMappings.Add(col.ColumnName, col.ColumnName);
                await bulk.WriteToServerAsync(table);
            }

            cmd.CommandText = @"
INSERT INTO CustomerCars (CustomerId, CarChassisNumber, RelationType, AssignedAt)
SELECT b.CustomerId, b.CarChassisNumber, b.RelationType, b.AssignedAt
FROM #CcBulk b
WHERE NOT EXISTS (
  SELECT 1 FROM CustomerCars x
  WHERE x.CustomerId = b.CustomerId
    AND x.CarChassisNumber = b.CarChassisNumber
    AND x.RelationType = b.RelationType
);
DROP TABLE #CcBulk;";
            await cmd.ExecuteNonQueryAsync();
        }

        private static async Task BulkDocumentsAsync(
            SqlConnection conn, int count, long custStart, long custEnd,
            string chassisPrefix, int carCount, ILogger? logger)
        {
            if (count <= 0) return;

            var table = new DataTable();
            table.Columns.Add("PowerOfAttorneyDuration", typeof(string));
            table.Columns.Add("RecipientName", typeof(string));
            table.Columns.Add("Description", typeof(string));
            table.Columns.Add("DocumentSigningDate", typeof(DateTime));
            table.Columns.Add("DocumentDeliveryDate", typeof(DateTime));
            table.Columns.Add("DocumentsSendDate", typeof(DateTime));
            table.Columns.Add("CreateAt", typeof(DateTime));
            table.Columns.Add("UpdateAt", typeof(DateTime));
            table.Columns.Add("RegisteredAt", typeof(DateTime));
            table.Columns.Add("CustomerId", typeof(int));
            table.Columns.Add("CarChassisNumber", typeof(string));
            table.Columns.Add("PowerOfAttorneyTypeId", typeof(int));

            const int batch = 15_000;
            var span = Math.Max(1, custEnd - custStart + 1);
            var now = DateTime.Now;
            var recipients = new[] { "دفترخانه ۱۲ تهران", "دفترخانه ۵ کرج", "وکیل نوری", "وکیل شریفی" };
            var durations = new[] { "۳ ماه", "۶ ماه", "۱ سال", "۲ سال" };

            for (int offset = 0; offset < count; offset += batch)
            {
                table.Clear();
                var n = Math.Min(batch, count - offset);
                for (int i = 0; i < n; i++)
                {
                    var seq = offset + i;
                    var signed = now.AddDays(-(seq % 700));
                    var row = table.NewRow();
                    row["PowerOfAttorneyDuration"] = durations[seq % durations.Length];
                    row["RecipientName"] = recipients[seq % recipients.Length];
                    row["Description"] = $"وکالت مقیاس {seq}";
                    row["DocumentSigningDate"] = signed;
                    row["DocumentDeliveryDate"] = signed.AddDays(1 + (seq % 5));
                    row["DocumentsSendDate"] = signed.AddDays(seq % 3);
                    row["CreateAt"] = signed;
                    row["UpdateAt"] = signed.AddDays(1);
                    row["RegisteredAt"] = signed.AddHours(2);
                    row["CustomerId"] = (int)(custStart + (seq % span));
                    row["CarChassisNumber"] = $"{chassisPrefix}{(seq % carCount):D8}";
                    row["PowerOfAttorneyTypeId"] = (seq % 2) + 1;
                    table.Rows.Add(row);
                }

                await WriteBulkAsync(conn, "Documents", table, new[]
                {
                    "PowerOfAttorneyDuration","RecipientName","Description",
                    "DocumentSigningDate","DocumentDeliveryDate","DocumentsSendDate",
                    "CreateAt","UpdateAt","RegisteredAt","CustomerId","CarChassisNumber","PowerOfAttorneyTypeId"
                });
                if ((offset / batch) % 10 == 0)
                    Console.WriteLine($"  docs {Math.Min(offset + n, count):N0}/{count:N0}");
            }

            logger?.LogInformation("Documents inserted: {Count:N0}", count);
        }

        private static async Task BulkNotesAsync(SqlConnection conn, int count, ILogger? logger)
        {
            if (count <= 0) return;

            var table = new DataTable();
            table.Columns.Add("Title", typeof(string));
            table.Columns.Add("Content", typeof(string));
            table.Columns.Add("DueDateTime", typeof(DateTime));
            table.Columns.Add("CreatedAt", typeof(DateTime));
            table.Columns.Add("IsNotified", typeof(bool));
            table.Columns.Add("IsCompleted", typeof(bool));

            const int batch = 20_000;
            var now = DateTime.Now;
            for (int offset = 0; offset < count; offset += batch)
            {
                table.Clear();
                var n = Math.Min(batch, count - offset);
                for (int i = 0; i < n; i++)
                {
                    var seq = offset + i;
                    var due = now.AddDays(-10 + (seq % 40)).AddHours(8 + (seq % 10));
                    var row = table.NewRow();
                    row["Title"] = NoteTitles[seq % NoteTitles.Length];
                    row["Content"] = $"یادداشت مقیاس شماره {seq}";
                    row["DueDateTime"] = due;
                    row["CreatedAt"] = due.AddDays(-((seq % 5) + 1));
                    row["IsNotified"] = seq % 4 == 0;
                    row["IsCompleted"] = seq % 5 == 0;
                    table.Rows.Add(row);
                }

                await WriteBulkAsync(conn, "Notes", table, new[]
                {
                    "Title","Content","DueDateTime","CreatedAt","IsNotified","IsCompleted"
                });
                if ((offset / batch) % 10 == 0)
                    Console.WriteLine($"  notes {Math.Min(offset + n, count):N0}/{count:N0}");
            }

            logger?.LogInformation("Notes inserted: {Count:N0}", count);
        }

        private static async Task WriteBulkAsync(SqlConnection conn, string tableName, DataTable table, string[] columns)
        {
            using var bulk = new SqlBulkCopy(conn, SqlBulkCopyOptions.TableLock | SqlBulkCopyOptions.CheckConstraints, null)
            {
                DestinationTableName = tableName,
                BatchSize = Math.Min(5000, table.Rows.Count),
                BulkCopyTimeout = 0,
                EnableStreaming = true
            };
            foreach (var col in columns)
                bulk.ColumnMappings.Add(col, col);
            await bulk.WriteToServerAsync(table);
        }

        private static async Task ExecAsync(SqlConnection conn, string sql)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandTimeout = 0;
            cmd.CommandText = sql;
            await cmd.ExecuteNonQueryAsync();
        }

        private static async Task<long> ScalarLongAsync(SqlConnection conn, string sql)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandTimeout = 0;
            cmd.CommandText = sql;
            var o = await cmd.ExecuteScalarAsync();
            return o == null || o == DBNull.Value ? 0 : Convert.ToInt64(o);
        }

        private static async Task<List<int>> LoadAgentIdsAsync(SqlConnection conn)
        {
            var list = new List<int>();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Id FROM Agents ORDER BY Id;";
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
                list.Add(r.GetInt32(0));
            return list;
        }

        private static async Task InsertDefaultAgentAsync(SqlConnection conn)
        {
            await ExecAsync(conn, @"
INSERT INTO Agents (Name, CreateAt, UpdateAt)
VALUES (N'کارشناس مقیاس', SYSUTCDATETIME(), SYSUTCDATETIME());");
        }

        private static async Task<string> ReadTotalsAsync(SqlConnection conn)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandTimeout = 0;
            cmd.CommandText = @"
SELECT
 (SELECT COUNT_BIG(*) FROM Customers) AS Customers,
 (SELECT COUNT_BIG(*) FROM Cars) AS Cars,
 (SELECT COUNT_BIG(*) FROM CustomerCars) AS Links,
 (SELECT COUNT_BIG(*) FROM Documents) AS Docs,
 (SELECT COUNT_BIG(*) FROM Notes) AS Notes;";
            await using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync()) return "(empty)";
            return $"Customers={r.GetInt64(0):N0}, Cars={r.GetInt64(1):N0}, Links={r.GetInt64(2):N0}, Docs={r.GetInt64(3):N0}, Notes={r.GetInt64(4):N0}";
        }
    }
}
