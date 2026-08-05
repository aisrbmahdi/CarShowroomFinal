using System.Data;
using System.Diagnostics;
using CarShowroom.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CarShowroom.Data
{
    /// <summary>
    /// High-volume Persian sample data via SqlBulkCopy.
    /// Lookup tables stay small (unique names). Main tables get ~N rows each.
    /// </summary>
    public static class BulkDataSeeder
    {
        private static readonly string[] FirstNames =
        {
            "علی", "محمد", "حسین", "رضا", "مهدی", "امیر", "حسینعلی", "سعید", "جواد", "احمد",
            "مریم", "زهرا", "فاطمه", "سارا", "نرگس", "مینا", "لیلا", "نازنین", "سمیرا", "الهام",
            "پارسا", "آرمان", "کیان", "نیما", "بهرام", "کامران", "داریوش", "فرهاد", "شهرام", "یوسف"
        };

        private static readonly string[] LastNames =
        {
            "محمدی", "حسینی", "رضایی", "کریمی", "موسوی", "جعفری", "احمدی", "حیدری", "صادقی", "نوری",
            "کاظمی", "مرادی", "باقری", "اکبری", "نجفی", "طاهری", "شریفی", "رحیمی", "عباسی", "فرهادی",
            "پناهی", "سلطانی", "یوسفی", "اسدی", "میرزایی", "قاسمی", "زمانی", "رستمی", "حکیمی", "نوروزی"
        };

        private static readonly string[] CarNames =
        {
            "پژو ۲۰۶", "پژو ۲۰۷", "پژو پارس", "سمند", "دنا", "دنا پلاس", "رانا", "سورن",
            "پراید", "تیبا", "تیبا ۲", "ساینا", "کوییک", "شاهین", "آریا", "اطلس",
            "تارا", "ریرا", "هایما S7", "هایما S5", "جک J4", "جک S5", "چری تیگو ۷", "ام‌وی‌ام X22",
            "کیا اسپورتیج", "هیوندای النترا", "تویوتا کرولا", "نیسان جوک", "رنو ساندرو", "بستیون T77"
        };

        private static readonly string[] Colors =
        {
            "سفید", "مشکی", "نقره‌ای", "خاکستری", "آبی", "قرمز", "سبز", "قهوه‌ای",
            "بژ", "زیتونی", "آلبالویی", "طوسی تیره", "آبی دریایی", "سفید صدفی"
        };

        private static readonly string[] Models =
        {
            "1395", "1396", "1397", "1398", "1399", "1400", "1401", "1402", "1403", "1404"
        };

        private static readonly string[] NoteTitles =
        {
            "پیگیری مشتری", "تماس با خریدار", "بررسی مدارک", "یادآوری تحویل", "هماهنگی کارشناس",
            "تمدید وکالت", "بازدید خودرو", "تسویه حساب", "پیگیری پلاک", "یادداشت داخلی"
        };

        private static readonly string[] NoteContents =
        {
            "لطفاً وضعیت پرونده را پیگیری کنید.",
            "با مشتری تماس گرفته شود.",
            "مدارک ناقص است و باید تکمیل شود.",
            "زمان بازدید خودرو هماهنگ شود.",
            "پرداخت باقیمانده را یادآوری کنید.",
            "برای امضای وکالت‌نامه هماهنگی لازم است."
        };

        private static readonly string[] RecipientHints =
        {
            "دفترخانه شماره ۱", "دفترخانه مرکزی", "نماینده فروش", "خریدار", "فروشنده", "کارشناس حقوقی"
        };

        private static readonly char[] PlateLetters =
        {
            'ب', 'پ', 'ت', 'ث', 'ج', 'د', 'ز', 'س', 'ش', 'ص', 'ط', 'ع', 'ف', 'ق', 'ک', 'گ', 'ل', 'م', 'ن', 'و', 'ه', 'ی'
        };

        public static async Task SeedAsync(IServiceProvider services, int targetCount, ILogger? logger = null)
        {
            if (targetCount < 1)
                throw new ArgumentOutOfRangeException(nameof(targetCount));

            using var scope = services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
            var cs = config.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Connection string DefaultConnection is missing.");

            logger?.LogInformation("Bulk seed started. Target per main table: {Count:N0}", targetCount);
            var sw = Stopwatch.StartNew();

            await context.Database.MigrateAsync();

            // Lookups stay tiny (unique Name). Seed a few thousand agents only.
            var agentIds = await EnsureAgentsAsync(context, Math.Min(5_000, Math.Max(50, targetCount / 200)), logger);
            var positionIds = await context.CarPositions.Select(p => p.Id).ToListAsync();
            var potIds = await context.PowerOfAttorneyTypes.Select(p => p.Id).ToListAsync();
            if (positionIds.Count == 0 || potIds.Count == 0)
                throw new InvalidOperationException("CarPositions / PowerOfAttorneyTypes must exist before bulk seed.");

            var existingCars = await context.Cars.CountAsync(c => c.ChassisNumber.StartsWith("BK"));
            var existingCustomers = await context.Customers.CountAsync(c => c.NationalCode.StartsWith("9"));
            var existingDocs = await context.Documents.CountAsync(d => d.Description != null && d.Description.StartsWith("داده آزمایشی"));
            var existingNotes = await context.Notes.CountAsync(n => n.Title.StartsWith("یادداشت آزمایشی"));

            var carsToAdd = Math.Max(0, targetCount - existingCars);
            var customersToAdd = Math.Max(0, targetCount - existingCustomers);
            var docsToAdd = Math.Max(0, targetCount - existingDocs);
            var notesToAdd = Math.Max(0, targetCount - existingNotes);

            logger?.LogInformation(
                "Remaining to insert — Cars:{Cars:N0} Customers:{Cust:N0} Documents:{Docs:N0} Notes:{Notes:N0}",
                carsToAdd, customersToAdd, docsToAdd, notesToAdd);

            var carOffset = existingCars; // chassis BK{offset+1}
            var customerStartId = (await context.Customers.MaxAsync(c => (int?)c.Id) ?? 0) + 1;

            if (carsToAdd > 0)
            {
                await BulkInsertCarsAsync(cs, carsToAdd, carOffset, agentIds, positionIds, logger);
            }

            if (customersToAdd > 0)
            {
                await BulkInsertCustomersAsync(cs, customersToAdd, customerStartId, carOffset, logger);
                await BulkInsertCustomerCarsAsync(cs, customersToAdd, customerStartId, carOffset, logger);
            }

            // Documents need customers+cars. Use BK chassis 1..targetCount and bulk customer ids.
            if (docsToAdd > 0)
            {
                var bulkCustomerIds = await GetBulkCustomerIdRangeAsync(context, targetCount);
                var bulkCarCount = await context.Cars.CountAsync(c => c.ChassisNumber.StartsWith("BK"));
                if (bulkCarCount == 0)
                    throw new InvalidOperationException("No bulk cars (BK*) found for documents.");
                await BulkInsertDocumentsAsync(cs, docsToAdd, existingDocs, bulkCustomerIds, bulkCarCount, potIds, logger);
            }

            if (notesToAdd > 0)
            {
                await BulkInsertNotesAsync(cs, notesToAdd, existingNotes, logger);
            }

            // Reseed identity for Customers if we used IDENTITY_INSERT
            await using (var conn = new SqlConnection(cs))
            {
                await conn.OpenAsync();
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
DECLARE @max int = (SELECT ISNULL(MAX(Id),0) FROM Customers);
DBCC CHECKIDENT ('Customers', RESEED, @max);";
                cmd.CommandTimeout = 120;
                await cmd.ExecuteNonQueryAsync();
            }

            sw.Stop();
            logger?.LogInformation("Bulk seed finished in {Elapsed}.", sw.Elapsed);

            var summary =
                $"Agents={await context.Agents.CountAsync():N0}, " +
                $"Cars={await context.Cars.CountAsync():N0}, " +
                $"Customers={await context.Customers.CountAsync():N0}, " +
                $"CustomerCars={await context.CustomerCars.CountAsync():N0}, " +
                $"Documents={await context.Documents.CountAsync():N0}, " +
                $"Notes={await context.Notes.CountAsync():N0}";
            logger?.LogInformation("Table counts: {Summary}", summary);
            Console.WriteLine($"Bulk seed done in {sw.Elapsed}");
            Console.WriteLine(summary);
        }

        private static async Task<List<int>> EnsureAgentsAsync(ApplicationDbContext context, int desired, ILogger? logger)
        {
            var existing = await context.Agents.CountAsync();
            var toAdd = Math.Max(0, desired - existing);
            if (toAdd > 0)
            {
                logger?.LogInformation("Adding {Count:N0} agents…", toAdd);
                var batch = new List<Agent>(capacity: Math.Min(toAdd, 1000));
                for (var i = 0; i < toAdd; i++)
                {
                    var n = existing + i + 1;
                    batch.Add(new Agent
                    {
                        Name = $"کارگزار {n}",
                        CreateAt = DateTime.Now.AddDays(-(n % 365))
                    });
                    if (batch.Count >= 1000)
                    {
                        context.Agents.AddRange(batch);
                        await context.SaveChangesAsync();
                        batch.Clear();
                    }
                }
                if (batch.Count > 0)
                {
                    context.Agents.AddRange(batch);
                    await context.SaveChangesAsync();
                }
            }
            return await context.Agents.Select(a => a.Id).ToListAsync();
        }

        private static async Task<(int MinId, int MaxId)> GetBulkCustomerIdRangeAsync(ApplicationDbContext context, int targetCount)
        {
            var query = context.Customers.Where(c => c.NationalCode.StartsWith("9"));
            if (!await query.AnyAsync())
                throw new InvalidOperationException("No bulk customers found for documents.");

            var minId = await query.MinAsync(c => c.Id);
            var maxId = await query.MaxAsync(c => c.Id);
            return (minId, maxId);
        }

        private static async Task BulkInsertCarsAsync(
            string cs, int count, int offset, List<int> agentIds, List<int> positionIds, ILogger? logger)
        {
            logger?.LogInformation("Inserting {Count:N0} cars…", count);
            const int batchSize = 20_000;
            var rnd = new Random(42);

            for (var start = 0; start < count; start += batchSize)
            {
                var n = Math.Min(batchSize, count - start);
                var table = NewCarsTable();
                for (var i = 0; i < n; i++)
                {
                    var idx = offset + start + i + 1;
                    var posId = positionIds[idx % positionIds.Count];
                    var created = DateTime.Now.AddDays(-(idx % 800)).AddMinutes(-(idx % 1440));
                    var soldAt = posId == 2 ? created.AddDays(idx % 30) : (object)DBNull.Value;
                    var plate = $"{rnd.Next(10, 99)}{PlateLetters[idx % PlateLetters.Length]}{rnd.Next(100, 999)}ایران{rnd.Next(10, 99)}";

                    table.Rows.Add(
                        $"BK{idx:D10}",
                        CarNames[idx % CarNames.Length],
                        plate,
                        Models[idx % Models.Length],
                        created.Date,
                        Colors[idx % Colors.Length],
                        $"{FirstNames[idx % FirstNames.Length]} {LastNames[(idx / 3) % LastNames.Length]}",
                        created,
                        created,
                        soldAt,
                        DBNull.Value, // CustomerId — links via CustomerCars
                        agentIds[idx % agentIds.Count],
                        posId
                    );
                }

                await BulkCopyAsync(cs, "Cars", table);
                logger?.LogInformation("  cars {Done:N0}/{Total:N0}", Math.Min(start + n, count), count);
            }
        }

        private static async Task BulkInsertCustomersAsync(
            string cs, int count, int startId, int carOffset, ILogger? logger)
        {
            logger?.LogInformation("Inserting {Count:N0} customers (IDENTITY_INSERT)…", count);
            const int batchSize = 20_000;

            await using (var conn = new SqlConnection(cs))
            {
                await conn.OpenAsync();
                await using (var enable = conn.CreateCommand())
                {
                    enable.CommandText = "SET IDENTITY_INSERT Customers ON;";
                    await enable.ExecuteNonQueryAsync();
                }

                for (var start = 0; start < count; start += batchSize)
                {
                    var n = Math.Min(batchSize, count - start);
                    var table = NewCustomersTable();
                    for (var i = 0; i < n; i++)
                    {
                        var id = startId + start + i;
                        var idx = start + i + 1;
                        var chassisIdx = carOffset + start + i + 1;
                        var created = DateTime.Now.AddDays(-(idx % 700));
                        var isBuyer = idx % 5 == 0;
                        // 10-digit national code starting with 9 (synthetic)
                        var national = $"9{(id % 1_000_000_000):D9}";

                        table.Rows.Add(
                            id,
                            national,
                            FirstNames[idx % FirstNames.Length],
                            LastNames[(idx / 2) % LastNames.Length],
                            $"09{(idx % 100000000):D9}"[..11],
                            idx % 7 == 0 ? $"021{idx % 10000000:D8}" : (object)DBNull.Value,
                            idx % 4 == 0 ? $"تهران، خیابان نمونه، پلاک {idx % 900 + 1}" : (object)DBNull.Value,
                            $"BK{chassisIdx:D10}",
                            created,
                            created,
                            created.AddDays(-(idx % 40)),
                            (int)(isBuyer ? CustomerType.Buyer : CustomerType.Seller)
                        );
                    }

                    await BulkCopyAsync(conn, "Customers", table, keepIdentity: true);
                    logger?.LogInformation("  customers {Done:N0}/{Total:N0}", Math.Min(start + n, count), count);
                }

                await using (var disable = conn.CreateCommand())
                {
                    disable.CommandText = "SET IDENTITY_INSERT Customers OFF;";
                    await disable.ExecuteNonQueryAsync();
                }
            }
        }

        private static async Task BulkInsertCustomerCarsAsync(
            string cs, int count, int customerStartId, int carOffset, ILogger? logger)
        {
            logger?.LogInformation("Inserting {Count:N0} customer-car links…", count);
            const int batchSize = 20_000;

            for (var start = 0; start < count; start += batchSize)
            {
                var n = Math.Min(batchSize, count - start);
                var table = NewCustomerCarsTable();
                for (var i = 0; i < n; i++)
                {
                    var idx = start + i + 1;
                    var customerId = customerStartId + start + i;
                    var chassisIdx = carOffset + start + i + 1;
                    var relation = idx % 5 == 0 ? "Buyer" : "Seller";
                    table.Rows.Add(
                        customerId,
                        $"BK{chassisIdx:D10}",
                        relation,
                        DateTime.Now.AddDays(-(idx % 400))
                    );
                }

                await BulkCopyAsync(cs, "CustomerCars", table);
                logger?.LogInformation("  customer-cars {Done:N0}/{Total:N0}", Math.Min(start + n, count), count);
            }
        }

        private static async Task BulkInsertDocumentsAsync(
            string cs, int count, int existingBulkDocs, (int MinId, int MaxId) customerRange, int bulkCarCount, List<int> potIds, ILogger? logger)
        {
            logger?.LogInformation("Inserting {Count:N0} documents…", count);
            const int batchSize = 20_000;
            var span = Math.Max(1, customerRange.MaxId - customerRange.MinId + 1);
            bulkCarCount = Math.Max(1, bulkCarCount);

            for (var start = 0; start < count; start += batchSize)
            {
                var n = Math.Min(batchSize, count - start);
                var table = NewDocumentsTable();
                for (var i = 0; i < n; i++)
                {
                    var idx = existingBulkDocs + start + i + 1;
                    var customerId = customerRange.MinId + ((start + i) % span);
                    var chassisNum = ((start + i) % bulkCarCount) + 1;
                    var chassis = $"BK{chassisNum:D10}";

                    var created = DateTime.Now.AddDays(-(idx % 600));
                    table.Rows.Add(
                        $"{30 + (idx % 60)} روز",
                        $"{RecipientHints[idx % RecipientHints.Length]} {FirstNames[idx % FirstNames.Length]}",
                        $"داده آزمایشی سند شماره {idx}",
                        created.AddDays(-2),
                        created.AddDays(-1),
                        created,
                        created,
                        created,
                        created,
                        customerId,
                        chassis,
                        potIds[idx % potIds.Count]
                    );
                }

                await BulkCopyAsync(cs, "Documents", table);
                logger?.LogInformation("  documents {Done:N0}/{Total:N0}", Math.Min(start + n, count), count);
            }
        }

        private static async Task BulkInsertNotesAsync(string cs, int count, int existingBulkNotes, ILogger? logger)
        {
            logger?.LogInformation("Inserting {Count:N0} notes…", count);
            const int batchSize = 20_000;

            for (var start = 0; start < count; start += batchSize)
            {
                var n = Math.Min(batchSize, count - start);
                var table = NewNotesTable();
                for (var i = 0; i < n; i++)
                {
                    var idx = existingBulkNotes + start + i + 1;
                    var created = DateTime.Now.AddDays(-(idx % 200));
                    var due = DateTime.Now.AddDays((idx % 60) - 20).AddHours(idx % 24);
                    table.Rows.Add(
                        $"یادداشت آزمایشی {idx} — {NoteTitles[idx % NoteTitles.Length]}",
                        NoteContents[idx % NoteContents.Length],
                        due,
                        created,
                        idx % 11 == 0,
                        idx % 7 == 0
                    );
                }

                await BulkCopyAsync(cs, "Notes", table);
                logger?.LogInformation("  notes {Done:N0}/{Total:N0}", Math.Min(start + n, count), count);
            }
        }

        private static DataTable NewCarsTable()
        {
            var t = new DataTable();
            t.Columns.Add("ChassisNumber", typeof(string));
            t.Columns.Add("Name", typeof(string));
            t.Columns.Add("LicensePlate", typeof(string));
            t.Columns.Add("Model", typeof(string));
            t.Columns.Add("EntryDate", typeof(DateTime)).AllowDBNull = true;
            t.Columns.Add("Color", typeof(string));
            t.Columns.Add("Owner", typeof(string));
            t.Columns.Add("CreateAt", typeof(DateTime)).AllowDBNull = true;
            t.Columns.Add("UpdateAt", typeof(DateTime)).AllowDBNull = true;
            t.Columns.Add("SoldAt", typeof(DateTime)).AllowDBNull = true;
            t.Columns.Add("CustomerId", typeof(int)).AllowDBNull = true;
            t.Columns.Add("AgentId", typeof(int)).AllowDBNull = true;
            t.Columns.Add("CarPositionId", typeof(int)).AllowDBNull = true;
            return t;
        }

        private static DataTable NewCustomersTable()
        {
            var t = new DataTable();
            t.Columns.Add("Id", typeof(int));
            t.Columns.Add("NationalCode", typeof(string));
            t.Columns.Add("FirstName", typeof(string));
            t.Columns.Add("LastName", typeof(string));
            t.Columns.Add("PhoneNumber", typeof(string));
            t.Columns.Add("LandlinePhone", typeof(string)).AllowDBNull = true;
            t.Columns.Add("Address", typeof(string)).AllowDBNull = true;
            t.Columns.Add("CarChassisNumber", typeof(string)).AllowDBNull = true;
            t.Columns.Add("CreateAt", typeof(DateTime)).AllowDBNull = true;
            t.Columns.Add("UpdateAt", typeof(DateTime)).AllowDBNull = true;
            t.Columns.Add("BuyAt", typeof(DateTime)).AllowDBNull = true;
            t.Columns.Add("Type", typeof(int));
            return t;
        }

        private static DataTable NewCustomerCarsTable()
        {
            var t = new DataTable();
            t.Columns.Add("CustomerId", typeof(int));
            t.Columns.Add("CarChassisNumber", typeof(string));
            t.Columns.Add("RelationType", typeof(string));
            t.Columns.Add("AssignedAt", typeof(DateTime)).AllowDBNull = true;
            return t;
        }

        private static DataTable NewDocumentsTable()
        {
            var t = new DataTable();
            t.Columns.Add("PowerOfAttorneyDuration", typeof(string)).AllowDBNull = true;
            t.Columns.Add("RecipientName", typeof(string)).AllowDBNull = true;
            t.Columns.Add("Description", typeof(string)).AllowDBNull = true;
            t.Columns.Add("DocumentSigningDate", typeof(DateTime)).AllowDBNull = true;
            t.Columns.Add("DocumentDeliveryDate", typeof(DateTime)).AllowDBNull = true;
            t.Columns.Add("DocumentsSendDate", typeof(DateTime)).AllowDBNull = true;
            t.Columns.Add("CreateAt", typeof(DateTime)).AllowDBNull = true;
            t.Columns.Add("UpdateAt", typeof(DateTime)).AllowDBNull = true;
            t.Columns.Add("RegisteredAt", typeof(DateTime)).AllowDBNull = true;
            t.Columns.Add("CustomerId", typeof(int));
            t.Columns.Add("CarChassisNumber", typeof(string)).AllowDBNull = true;
            t.Columns.Add("PowerOfAttorneyTypeId", typeof(int)).AllowDBNull = true;
            return t;
        }

        private static DataTable NewNotesTable()
        {
            var t = new DataTable();
            t.Columns.Add("Title", typeof(string));
            t.Columns.Add("Content", typeof(string));
            t.Columns.Add("DueDateTime", typeof(DateTime));
            t.Columns.Add("CreatedAt", typeof(DateTime));
            t.Columns.Add("IsNotified", typeof(bool));
            t.Columns.Add("IsCompleted", typeof(bool));
            return t;
        }

        private static async Task BulkCopyAsync(string cs, string tableName, DataTable table, bool keepIdentity = false)
        {
            await using var conn = new SqlConnection(cs);
            await conn.OpenAsync();
            await BulkCopyAsync(conn, tableName, table, keepIdentity);
        }

        private static async Task BulkCopyAsync(SqlConnection conn, string tableName, DataTable table, bool keepIdentity = false)
        {
            var options = SqlBulkCopyOptions.TableLock | SqlBulkCopyOptions.CheckConstraints;
            if (keepIdentity)
                options |= SqlBulkCopyOptions.KeepIdentity;

            using var bulk = new SqlBulkCopy(conn, options, null)
            {
                DestinationTableName = tableName,
                BatchSize = 5000,
                BulkCopyTimeout = 0
            };

            foreach (DataColumn col in table.Columns)
                bulk.ColumnMappings.Add(col.ColumnName, col.ColumnName);

            await bulk.WriteToServerAsync(table);
        }
    }
}
