using CarShowroom.Helpers;
using CarShowroom.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CarShowroom.Data
{
    /// <summary>
    /// Inserts a large realistic demo dataset when core business tables are empty.
    /// Idempotent: skips if Cars already has rows.
    /// </summary>
    public static class DemoDataSeeder
    {
        public static async Task SeedAsync(IServiceProvider serviceProvider)
        {
            using var scope = serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var logger = scope.ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger("DemoDataSeeder");

            var now = DateTime.Now;
            var rng = new Random(20261121);

            // ----- Extra staff users (always ensure) -----
            var staffUsers = new (string UserName, string Email, string Password, string Role)[]
            {
                ("manager", "manager@carshowroom.com", "1234", AppRoles.Manager),
                ("seller1", "seller1@carshowroom.com", "1234", AppRoles.User),
                ("seller2", "seller2@carshowroom.com", "1234", AppRoles.User),
                ("viewer", "viewer@carshowroom.com", "1234", AppRoles.User),
            };

            var userIds = new List<string>();
            var admin = await userManager.FindByNameAsync("jahankhodro");
            if (admin != null)
                userIds.Add(admin.Id);

            foreach (var (userName, email, password, role) in staffUsers)
            {
                var existing = await userManager.FindByNameAsync(userName);
                if (existing == null)
                {
                    var user = new ApplicationUser
                    {
                        UserName = userName,
                        Email = email,
                        EmailConfirmed = true
                    };
                    var result = await userManager.CreateAsync(user, password);
                    if (result.Succeeded)
                    {
                        await userManager.AddToRoleAsync(user, role);
                        userIds.Add(user.Id);
                    }
                }
                else
                {
                    userIds.Add(existing.Id);
                }
            }

            if (await context.Cars.AsNoTracking().AnyAsync())
            {
                logger?.LogInformation("Demo bulk seed skipped: Cars table already has data.");
                return;
            }

            logger?.LogInformation("Seeding demo data for all tables...");

            // ----- Agents -----
            var agentNames = new[]
            {
                "علی رضایی", "محمد کریمی", "حسین موسوی", "رضا احمدی", "امیر حسینی",
                "سعید محمدی", "مهدی جعفری", "پویا نوری", "فرهاد اکبری", "کامران صادقی",
                "بهرام قاسمی", "نیما شریفی", "هادی مرادی", "یوسف کاظمی", "بابک نجفی",
                "داریوش حیدری", "مجید رحیمی", "شاهین طاهری", "احسان غفاری", "آرش سلیمانی"
            };

            var agents = agentNames.Select((name, i) => new Agent
            {
                Name = name,
                CreateAt = now.AddDays(-180 + i * 3),
                UpdateAt = now.AddDays(-30 + i)
            }).ToList();
            context.Agents.AddRange(agents);
            await context.SaveChangesAsync();

            // ----- Business plan -----
            var plan = await context.BusinessPlanSettings.FirstOrDefaultAsync(p => p.Id == 1);
            if (plan != null)
            {
                plan.ParkingCapacity = 120;
                plan.TargetEntries = 80;
                plan.TargetExits = 70;
                plan.TargetDocuments = 90;
                plan.PersianYear = 1404;
                plan.PersianMonth = 8;
                plan.UpdatedAt = now;
            }

            // ----- Customers -----
            var firstNames = new[]
            {
                "علی", "محمد", "حسین", "رضا", "امیر", "سعید", "مهدی", "احمد", "حسن", "جواد",
                "فاطمه", "زهرا", "مریم", "سارا", "نرگس", "لیلا", "مینا", "الهام", "نازنین", "شیما",
                "پارسا", "آرین", "کیان", "نیما", "پویا", "سامان", "آرمین", "سینا", "یاسین", "رادین"
            };
            var lastNames = new[]
            {
                "رضایی", "محمدی", "حسینی", "کریمی", "موسوی", "احمدی", "جعفری", "نوری", "اکبری", "صادقی",
                "قاسمی", "شریفی", "مرادی", "کاظمی", "نجفی", "حیدری", "رحیمی", "طاهری", "غفاری", "سلیمانی",
                "نظری", "عباسی", "باقری", "یوسفی", "اسدی", "جوان", "فرهادی", "آقایی", "صحرایی", "ملکی"
            };
            var cities = new[]
            {
                "تهران، خیابان ولیعصر", "تهران، جردن", "کرج، مهرشهر", "اصفهان، خیابان چهارباغ",
                "شیراز، بلوار زند", "مشهد، وکیل‌آباد", "تبریز، ولیعصر", "اهواز، کیانپارس",
                "قم، بلوار امین", "رشت، گلسار", "یزد، صفائیه", "کرمان، خیابان شریعتی",
                "همدان، بوعلی", "اراک، کیان", "ساری، خیابان فرهنگ", "بندرعباس، امام خمینی"
            };

            var customers = new List<Customer>(120);
            for (int i = 0; i < 120; i++)
            {
                var isSeller = i % 2 == 0;
                var created = now.AddDays(-rng.Next(5, 400)).AddHours(-rng.Next(0, 20));
                customers.Add(new Customer
                {
                    NationalCode = $"00{i + 1:D8}",
                    FirstName = firstNames[i % firstNames.Length],
                    LastName = lastNames[(i * 3) % lastNames.Length],
                    PhoneNumber = $"09{rng.Next(10, 40)}{rng.Next(10000000, 99999999)}"[..11],
                    LandlinePhone = i % 3 == 0 ? $"021{rng.Next(10000000, 99999999)}"[..11] : null,
                    Address = cities[i % cities.Length] + $"، پلاک {rng.Next(1, 200)}",
                    CreateAt = created,
                    UpdateAt = created.AddDays(rng.Next(0, 20)),
                    BuyAt = isSeller ? null : created.AddDays(rng.Next(1, 40)),
                    Type = isSeller ? CustomerType.Seller : CustomerType.Buyer
                });
            }
            context.Customers.AddRange(customers);
            await context.SaveChangesAsync();

            // ----- Cars -----
            var carModels = new (string Name, string Model)[]
            {
                ("پژو ۲۰۶ تیپ ۵", "1402"), ("پژو ۲۰۷ دنده‌ای", "1403"), ("پژو پارس XU7", "1401"),
                ("سمند LX", "1400"), ("دنا پلاس توربو", "1403"), ("دنا معمولی", "1401"),
                ("تیبا ۲", "1402"), ("کوییک R", "1403"), ("شاهین G", "1403"), ("ساینا S", "1402"),
                ("رانا پلاس", "1402"), ("سورن پلاس", "1403"), ("آریسان ۲", "1401"), ("پراید ۱۳۱", "1398"),
                ("هایما S7", "1402"), ("جک S5", "1401"), ("چری تیگو ۷", "1403"), ("ام‌وی‌ام X22", "1402"),
                ("کیا سراتو", "1399"), ("هیوندای النترا", "1398"), ("تویوتا کرولا", "1397"),
                ("بنز E200", "1395"), ("بی‌ام‌و ۳۲۰", "1396"), ("لکسوس NX", "1399"),
                ("رنو تالیسمان", "1398"), ("پژو ۲۰۰۸", "1399"), ("سیتروئن C3", "1400"),
                ("فیدلیتی پرایم", "1403"), ("دیگنیتی پرایم", "1403"), ("ریرا", "1403")
            };
            var colors = new[] { "سفید", "مشکی", "خاکستری", "نقره‌ای", "آبی", "قرمز", "نوک‌مدادی", "بژ", "سبز", "قهوه‌ای" };
            var plateLetters = new[] { "ب", "ج", "د", "س", "ص", "ط", "ق", "ل", "م", "ن", "و", "ه", "ی" };

            var sellersForLegacy = customers.Where(c => c.Type == CustomerType.Seller).ToList();
            var cars = new List<Car>(150);
            for (int i = 0; i < 150; i++)
            {
                var (name, model) = carModels[i % carModels.Length];
                var inParking = i % 5 != 0; // ~80% parked
                var entry = now.AddDays(-rng.Next(1, 350)).Date.AddHours(rng.Next(8, 18));
                var agent = agents[i % agents.Count];
                var seller = sellersForLegacy[i % sellersForLegacy.Count];

                // CustomerId is unique (legacy 1:1) — only one car per seller via this column
                int? legacyCustomerId = i < sellersForLegacy.Count ? sellersForLegacy[i].Id : null;
                var ownerCustomer = legacyCustomerId.HasValue
                    ? sellersForLegacy[i]
                    : seller;

                cars.Add(new Car
                {
                    ChassisNumber = $"IR{1400 + (i % 5)}{i + 1:D8}XYZ",
                    Name = name,
                    Model = model,
                    Color = colors[i % colors.Length],
                    LicensePlate = $"{rng.Next(10, 99)}{plateLetters[i % plateLetters.Length]}{rng.Next(100, 999)}-{rng.Next(10, 99)}",
                    Owner = $"{ownerCustomer.FirstName} {ownerCustomer.LastName}",
                    EntryDate = entry,
                    CreateAt = entry.AddHours(1),
                    UpdateAt = entry.AddDays(rng.Next(0, 30)),
                    SoldAt = inParking ? null : entry.AddDays(rng.Next(5, 90)),
                    AgentId = agent.Id,
                    CarPositionId = inParking ? 1 : 2,
                    CustomerId = legacyCustomerId
                });
            }
            context.Cars.AddRange(cars);
            await context.SaveChangesAsync();

            for (int i = 0; i < Math.Min(sellersForLegacy.Count, cars.Count); i++)
            {
                if (string.IsNullOrEmpty(sellersForLegacy[i].CarChassisNumber))
                    sellersForLegacy[i].CarChassisNumber = cars[i].ChassisNumber;
            }
            await context.SaveChangesAsync();

            // ----- CustomerCars (Seller + Buyer links) -----
            var customerCars = new List<CustomerCar>();
            var buyers = customers.Where(c => c.Type == CustomerType.Buyer).ToList();
            var sellers = customers.Where(c => c.Type == CustomerType.Seller).ToList();

            for (int i = 0; i < cars.Count; i++)
            {
                var car = cars[i];
                var seller = sellers[i % sellers.Count];
                customerCars.Add(new CustomerCar
                {
                    CustomerId = seller.Id,
                    CarChassisNumber = car.ChassisNumber,
                    RelationType = "Seller",
                    AssignedAt = car.EntryDate ?? now.AddDays(-i)
                });

                // Buyers for exited cars + some parked reserved deals
                if (car.CarPositionId == 2 || i % 3 == 0)
                {
                    var buyer = buyers[i % buyers.Count];
                    customerCars.Add(new CustomerCar
                    {
                        CustomerId = buyer.Id,
                        CarChassisNumber = car.ChassisNumber,
                        RelationType = "Buyer",
                        AssignedAt = (car.SoldAt ?? car.EntryDate ?? now).AddDays(-1)
                    });
                }
            }
            context.CustomerCars.AddRange(customerCars);
            await context.SaveChangesAsync();

            // ----- Documents -----
            var recipients = new[] { "دفترخانه شماره ۱۲ تهران", "دفترخانه شماره ۵ کرج", "آقای وکیل نوری", "خانم وکیل شریفی", "نمایشگاه همکار" };
            var durations = new[] { "۳ ماه", "۶ ماه", "۱ سال", "۲ سال", "نامحدود" };
            var docs = new List<Document>();
            for (int i = 0; i < 100; i++)
            {
                var car = cars[i % cars.Count];
                var customer = i % 2 == 0
                    ? sellers[i % sellers.Count]
                    : buyers[i % buyers.Count];
                var signed = (car.EntryDate ?? now).AddDays(rng.Next(0, 20));
                docs.Add(new Document
                {
                    CustomerId = customer.Id,
                    CarChassisNumber = car.ChassisNumber,
                    PowerOfAttorneyTypeId = (i % 2) + 1,
                    PowerOfAttorneyDuration = durations[i % durations.Length],
                    RecipientName = recipients[i % recipients.Length],
                    Description = $"وکالت خودرو {car.Name} — پرونده شماره {1000 + i}",
                    DocumentSigningDate = signed,
                    DocumentDeliveryDate = signed.AddDays(rng.Next(1, 7)),
                    DocumentsSendDate = signed.AddDays(rng.Next(0, 3)),
                    RegisteredAt = signed.AddHours(2),
                    CreateAt = signed,
                    UpdateAt = signed.AddDays(1)
                });
            }
            context.Documents.AddRange(docs);

            // ----- Notes -----
            var noteTitles = new[]
            {
                "تماس با فروشنده", "پیگیری مدارک", "بررسی پلاک", "قرار ملاقات خریدار",
                "انتقال سند", "یادآوری پرداخت", "کارشناسی رنگ", "هماهنگی بیمه",
                "پیگیری وکالت", "تحویل خودرو", "چک مدارک هویتی", "پیگیری پارکینگ"
            };
            var notes = new List<Note>();
            for (int i = 0; i < 50; i++)
            {
                var due = now.AddDays(rng.Next(-10, 30)).AddHours(rng.Next(8, 20));
                notes.Add(new Note
                {
                    Title = noteTitles[i % noteTitles.Length],
                    Content = $"یادداشت شماره {i + 1}: پیگیری پرونده نمایشگاه جهان خودرو.",
                    DueDateTime = due,
                    CreatedAt = due.AddDays(-rng.Next(1, 10)),
                    IsNotified = i % 4 == 0,
                    IsCompleted = i % 5 == 0
                });
            }
            context.Notes.AddRange(notes);

            // ----- Entertainment -----
            var gameTypes = new[] { "quiz", "memory", "reaction", "puzzle", "daily" };
            foreach (var uid in userIds.Distinct())
            {
                var user = await userManager.FindByIdAsync(uid);
                var display = user?.UserName ?? "کاربر";
                var existingStats = await context.EntertainmentUserStats.FindAsync(uid);
                if (existingStats == null)
                {
                    context.EntertainmentUserStats.Add(new EntertainmentUserStats
                    {
                        UserId = uid,
                        DisplayName = display,
                        TotalPoints = rng.Next(50, 2500),
                        LoginStreak = rng.Next(1, 21),
                        LastVisitDate = now.AddDays(-rng.Next(0, 5)),
                        BadgesJson = "[\"starter\",\"active\"]",
                        UpdatedAt = DateTime.UtcNow
                    });
                }
                else
                {
                    existingStats.TotalPoints = Math.Max(existingStats.TotalPoints, rng.Next(100, 2000));
                    existingStats.LoginStreak = Math.Max(existingStats.LoginStreak, rng.Next(3, 15));
                    existingStats.UpdatedAt = DateTime.UtcNow;
                }

                for (int g = 0; g < 8; g++)
                {
                    context.EntertainmentScoreLogs.Add(new EntertainmentScoreLog
                    {
                        UserId = uid,
                        DisplayName = display,
                        GameType = gameTypes[g % gameTypes.Length],
                        Points = rng.Next(5, 120),
                        CreatedAt = DateTime.UtcNow.AddDays(-rng.Next(0, 60))
                    });
                }
            }

            // ----- Social Telegram -----
            if (!await context.SocialTelegramSettings.AnyAsync())
            {
                context.SocialTelegramSettings.Add(new SocialTelegramSettings
                {
                    Id = 1,
                    ApiId = 12345678,
                    ApiHash = "demo_api_hash_not_real",
                    PhoneNumber = "+989121234567",
                    AccountName = "جهان خودرو دمو",
                    IsConnected = true,
                    LastSyncAt = now.AddHours(-2),
                    LastConnectivityOk = true,
                    LastConnectivityAt = now.AddMinutes(-30),
                    LastConnectivityMessage = "اتصال آزمایشی موفق",
                    UpdatedAt = now
                });
            }

            var channelDefs = new (long TgId, string Title, string Username)[]
            {
                (-1001111111111, "بازار خودرو تهران", "bazar_khodro_tehran"),
                (-1001222222222, "آگهی ماشین ایران", "agahi_mashin_iran"),
                (-1001333333333, "خرید فروش پژو", "peugeot_buy_sell"),
                (-1001444444444, "خودروهای صفر", "zero_cars_ir"),
                (-1001555555555, "نمایشگاه‌داران ایران", "namayeshgahdaran")
            };

            var channels = new List<SocialTelegramChannel>();
            foreach (var (tgId, title, username) in channelDefs)
            {
                channels.Add(new SocialTelegramChannel
                {
                    TelegramChannelId = tgId,
                    AccessHash = rng.NextInt64(1_000_000_000, 9_000_000_000),
                    Title = title,
                    Username = username,
                    IsSelected = true,
                    LastSyncedMessageId = rng.Next(1000, 5000),
                    LastSyncedAt = now.AddHours(-rng.Next(1, 48)),
                    AddedAt = now.AddDays(-rng.Next(10, 90))
                });
            }
            context.SocialTelegramChannels.AddRange(channels);
            await context.SaveChangesAsync();

            var adModels = carModels.Select(m => m.Name).ToArray();
            var messages = new List<SocialTelegramMessage>();
            int msgLocalId = 1;
            foreach (var ch in channels)
            {
                for (int i = 0; i < 40; i++)
                {
                    var modelName = adModels[(msgLocalId + i) % adModels.Length];
                    var price = rng.Next(350, 2800) * 1_000_000;
                    var phone = $"09{rng.Next(10, 40)}{rng.Next(10000000, 99999999)}"[..11];
                    var msgDate = now.AddDays(-rng.Next(0, 45)).AddHours(-rng.Next(0, 20));
                    messages.Add(new SocialTelegramMessage
                    {
                        ChannelId = ch.Id,
                        TelegramMessageId = msgLocalId++,
                        Text = $"فروش {modelName}\nرنگ {colors[i % colors.Length]}\nقیمت: {price:N0} تومان\nتماس: {phone}",
                        ExtractedPhone = phone,
                        ExtractedPrice = price.ToString("N0"),
                        ExtractedModel = modelName,
                        MessageDate = msgDate,
                        SyncedAt = msgDate.AddMinutes(5),
                        IsHidden = i % 17 == 0
                    });
                }
            }
            context.SocialTelegramMessages.AddRange(messages);

            var searches = new[]
            {
                "پژو ۲۰۶", "دنا پلاس", "شاهین", "تیبا", "هایما", "فیدلیتی", "سمند", "کوییک", "چری تیگو", "آبی صفر"
            };
            foreach (var q in searches)
            {
                context.SocialTelegramSavedSearches.Add(new SocialTelegramSavedSearch
                {
                    Query = q,
                    AlertEnabled = true,
                    LastNotifiedMessageId = 0,
                    CreatedAt = now.AddDays(-rng.Next(1, 30))
                });
            }

            await context.SaveChangesAsync();
            logger?.LogInformation(
                "Demo seed complete: {Agents} agents, {Customers} customers, {Cars} cars, {Links} links, {Docs} docs, {Notes} notes, {Msgs} telegram messages.",
                agents.Count, customers.Count, cars.Count, customerCars.Count, docs.Count, notes.Count, messages.Count);
        }

        /// <summary>
        /// Idempotent samples: a few customers each linked to multiple cars (visible near top of Customers list).
        /// Safe to run when the DB already has bulk data.
        /// </summary>
        public static async Task EnsureMultiCarSamplesAsync(IServiceProvider serviceProvider)
        {
            using var scope = serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var logger = scope.ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger("DemoDataSeeder");

            var samples = new (string NationalCode, string FirstName, string LastName, CustomerType Type, int CarCount)[]
            {
                ("9900112233", "نمونه‌فروشنده", "چندخودرو", CustomerType.Seller, 4),
                ("9900112244", "نمونه‌خریدار", "چندخودرو", CustomerType.Buyer, 3),
                ("9900112255", "نمونه‌مختلط", "چندخودرو", CustomerType.Seller, 5),
            };

            var now = DateTime.Now;
            var agentId = await context.Agents.AsNoTracking().Select(a => (int?)a.Id).FirstOrDefaultAsync();
            var parkedId = await context.CarPositions.AsNoTracking()
                .Where(p => p.Name == "پارکینگ")
                .Select(p => (int?)p.Id)
                .FirstOrDefaultAsync() ?? 1;

            var carCatalog = new (string Name, string Model, string Color)[]
            {
                ("دنا پلاس توربو", "1403", "سفید"),
                ("پژو ۲۰۷ دنده‌ای", "1403", "مشکی"),
                ("شاهین G", "1402", "خاکستری"),
                ("هایما S7", "1402", "نقره‌ای"),
                ("فیدلیتی پرایم", "1403", "آبی"),
                ("چری تیگو ۷", "1403", "قرمز"),
                ("کوییک R", "1402", "سفید"),
                ("سمند LX", "1400", "نوک‌مدادی"),
            };

            var createdCustomers = 0;
            var createdCars = 0;
            var createdLinks = 0;

            for (var s = 0; s < samples.Length; s++)
            {
                var sample = samples[s];
                var customer = await context.Customers
                    .FirstOrDefaultAsync(c => c.NationalCode == sample.NationalCode);

                if (customer == null)
                {
                    customer = new Customer
                    {
                        NationalCode = sample.NationalCode,
                        FirstName = sample.FirstName,
                        LastName = sample.LastName,
                        PhoneNumber = $"0912{2000000 + s:D7}"[..11],
                        LandlinePhone = $"021{88000000 + s}"[..11],
                        Address = "تهران، نمونه مشتریان چندخودرویی",
                        Type = sample.Type,
                        CreateAt = now.AddMinutes(-s),
                        UpdateAt = now,
                        BuyAt = sample.Type == CustomerType.Buyer ? now.AddDays(-10) : null
                    };
                    context.Customers.Add(customer);
                    await context.SaveChangesAsync();
                    createdCustomers++;
                }
                else
                {
                    // Keep samples near the top of the newest-first list without changing other fields.
                    customer.CreateAt = now.AddMinutes(-s);
                    customer.UpdateAt = now;
                    if (string.IsNullOrWhiteSpace(customer.FirstName))
                        customer.FirstName = sample.FirstName;
                    if (string.IsNullOrWhiteSpace(customer.LastName))
                        customer.LastName = sample.LastName;
                }

                var existingChassis = await context.CustomerCars.AsNoTracking()
                    .Where(cc => cc.CustomerId == customer.Id)
                    .Select(cc => cc.CarChassisNumber)
                    .ToListAsync();
                var have = existingChassis.Count;
                if (!string.IsNullOrEmpty(customer.CarChassisNumber)
                    && !existingChassis.Contains(customer.CarChassisNumber, StringComparer.OrdinalIgnoreCase))
                    have++;

                for (var i = have; i < sample.CarCount; i++)
                {
                    var chassis = $"MULTI{sample.NationalCode[^4..]}{i + 1:D2}XYZ";
                    var existsCar = await context.Cars.AsNoTracking()
                        .AnyAsync(c => c.ChassisNumber == chassis);
                    if (!existsCar)
                    {
                        var (name, model, color) = carCatalog[(s * 3 + i) % carCatalog.Length];
                        var entry = now.AddDays(-(i + 1) * 3).Date.AddHours(10);
                        context.Cars.Add(new Car
                        {
                            ChassisNumber = chassis,
                            Name = name,
                            Model = model,
                            Color = color,
                            LicensePlate = $"{10 + s}ب{100 + i}-{1 + s}{i}",
                            Owner = $"{customer.FirstName} {customer.LastName}",
                            EntryDate = entry,
                            CreateAt = entry,
                            UpdateAt = entry,
                            AgentId = agentId,
                            CarPositionId = parkedId,
                            CustomerId = null
                        });
                        createdCars++;
                    }

                    var relType = sample.Type == CustomerType.Buyer ? "Buyer" : "Seller";
                    var linkExists = await context.CustomerCars.AsNoTracking()
                        .AnyAsync(cc =>
                            cc.CustomerId == customer.Id
                            && cc.CarChassisNumber == chassis
                            && cc.RelationType == relType);
                    if (!linkExists)
                    {
                        context.CustomerCars.Add(new CustomerCar
                        {
                            CustomerId = customer.Id,
                            CarChassisNumber = chassis,
                            RelationType = relType,
                            AssignedAt = now.AddDays(-(i + 1))
                        });
                        createdLinks++;
                    }

                    if (string.IsNullOrEmpty(customer.CarChassisNumber))
                        customer.CarChassisNumber = chassis;
                }

                await context.SaveChangesAsync();
            }

            if (createdCustomers + createdCars + createdLinks > 0)
            {
                logger?.LogInformation(
                    "Multi-car samples ensured: +{Customers} customers, +{Cars} cars, +{Links} links.",
                    createdCustomers, createdCars, createdLinks);
            }
            else
            {
                logger?.LogInformation("Multi-car samples already present.");
            }
        }
    }
}
