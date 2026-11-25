using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using CarShowroom.Models;

namespace CarShowroom.Data
{
    /// <summary>EF Core context: showroom tables plus ASP.NET Identity.</summary>
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Car> Cars { get; set; }
        public DbSet<Customer> Customers { get; set; }
        public DbSet<Document> Documents { get; set; }
        public DbSet<Agent> Agents { get; set; }
        public DbSet<CarPosition> CarPositions { get; set; }
        public DbSet<PowerOfAttorneyType> PowerOfAttorneyTypes { get; set; }
        public DbSet<Note> Notes { get; set; }
        public DbSet<CustomerCar> CustomerCars { get; set; }
        public DbSet<BusinessPlanSettings> BusinessPlanSettings { get; set; }
        public DbSet<EntertainmentUserStats> EntertainmentUserStats { get; set; }
        public DbSet<EntertainmentScoreLog> EntertainmentScoreLogs { get; set; }
        public DbSet<SocialTelegramSettings> SocialTelegramSettings { get; set; }
        public DbSet<SocialTelegramChannel> SocialTelegramChannels { get; set; }
        public DbSet<SocialTelegramMessage> SocialTelegramMessages { get; set; }
        public DbSet<SocialTelegramSavedSearch> SocialTelegramSavedSearches { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<BusinessPlanSettings>()
                .HasData(new BusinessPlanSettings
                {
                    Id = 1,
                    ParkingCapacity = 0,
                    TargetEntries = 0,
                    TargetExits = 0,
                    TargetDocuments = 0,
                    PersianYear = 1404,
                    PersianMonth = 1,
                    UpdatedAt = new DateTime(2026, 8, 5, 0, 0, 0, DateTimeKind.Utc)
                });

            // ============================================================
            //  رابطه جدید Many-to-Many (CustomerCar)
            // ============================================================
            builder.Entity<CustomerCar>()
                .HasKey(cc => cc.Id);

            builder.Entity<CustomerCar>()
                .HasOne(cc => cc.Customer)
                .WithMany(c => c.CustomerCars)
                .HasForeignKey(cc => cc.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<CustomerCar>()
                .HasOne(cc => cc.Car)
                .WithMany(c => c.CustomerCars)
                .HasForeignKey(cc => cc.CarChassisNumber)
                .HasPrincipalKey(c => c.ChassisNumber)
                .OnDelete(DeleteBehavior.Restrict);

            // ایندکس برای جلوگیری از تکراری شدن
            builder.Entity<CustomerCar>()
                .HasIndex(cc => new { cc.CustomerId, cc.CarChassisNumber, cc.RelationType })
                .IsUnique();

            // ============================================================
            //  رابطه قدیمی One-to-One (برای داده‌های قبلی)
            // ============================================================
            builder.Entity<Car>()
                .HasOne(c => c.Customer)
                .WithOne(c => c.Car)
                .HasForeignKey<Car>(c => c.CustomerId)
                .OnDelete(DeleteBehavior.SetNull);

            // ============================================================
            //  سایر تنظیمات
            // ============================================================

            // Car → Agent
            builder.Entity<Car>()
                .HasOne(c => c.Agent)
                .WithMany()
                .HasForeignKey(c => c.AgentId)
                .OnDelete(DeleteBehavior.SetNull);

            // Car → CarPosition
            builder.Entity<Car>()
                .HasOne(c => c.CarPosition)
                .WithMany()
                .HasForeignKey(c => c.CarPositionId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.Entity<Customer>()
                .HasIndex(c => c.NationalCode);

            builder.Entity<Customer>()
                .HasIndex(c => c.CreateAt);

            builder.Entity<Customer>()
                .HasIndex(c => c.FirstName);

            builder.Entity<Customer>()
                .HasIndex(c => c.LastName);

            builder.Entity<Customer>()
                .HasIndex(c => c.PhoneNumber);

            builder.Entity<Customer>()
                .HasIndex(c => c.LandlinePhone);

            builder.Entity<Car>()
                .HasIndex(c => c.SoldAt);

            builder.Entity<Car>()
                .HasIndex(c => c.EntryDate);

            builder.Entity<Car>()
                .HasIndex(c => c.CreateAt);

            builder.Entity<Car>()
                .HasIndex(c => c.Name);

            builder.Entity<Car>()
                .HasIndex(c => new { c.CarPositionId, c.CreateAt });

            builder.Entity<Car>()
                .HasIndex(c => new { c.CarPositionId, c.EntryDate });

            builder.Entity<Car>()
                .HasIndex(c => new { c.CarPositionId, c.SoldAt });

            builder.Entity<Car>()
                .HasIndex(c => c.Owner);

            builder.Entity<Car>()
                .HasIndex(c => c.LicensePlate);

            builder.Entity<CustomerCar>()
                .HasIndex(cc => cc.AssignedAt);

            builder.Entity<CustomerCar>()
                .HasIndex(cc => new { cc.CustomerId, cc.AssignedAt });

            builder.Entity<Document>()
                .HasIndex(d => d.CreateAt);

            builder.Entity<Document>()
                .HasIndex(d => d.CustomerId);

            builder.Entity<Document>()
                .HasIndex(d => d.CarChassisNumber);

            builder.Entity<Document>()
                .HasIndex(d => d.DocumentSigningDate);

            builder.Entity<Note>()
                .HasIndex(n => n.DueDateTime);

            builder.Entity<Note>()
                .HasIndex(n => new { n.DueDateTime, n.Id });

            builder.Entity<Note>()
                .HasIndex(n => n.CreatedAt);

            builder.Entity<Note>()
                .HasIndex(n => new { n.IsNotified, n.IsCompleted, n.DueDateTime });

            // Document configurations
            builder.Entity<Document>()
                .HasOne(d => d.Customer)
                .WithMany(c => c.Documents)
                .HasForeignKey(d => d.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Document>()
                .HasOne(d => d.Car)
                .WithMany()
                .HasForeignKey(d => d.CarChassisNumber)
                .HasPrincipalKey(c => c.ChassisNumber)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Document>()
                .HasOne(d => d.PowerOfAttorneyType)
                .WithMany()
                .HasForeignKey(d => d.PowerOfAttorneyTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            // Agent
            builder.Entity<Agent>()
                .HasIndex(a => a.Name)
                .IsUnique();

            // CarPosition
            builder.Entity<CarPosition>()
                .HasIndex(cp => cp.Name)
                .IsUnique();

            // PowerOfAttorneyType
            builder.Entity<PowerOfAttorneyType>()
                .HasIndex(p => p.Name)
                .IsUnique();

            // Seed Data
            builder.Entity<CarPosition>().HasData(
                new CarPosition { Id = 1, Name = "پارکینگ" },
                new CarPosition { Id = 2, Name = "خروج از پارکینگ" }
            );

            builder.Entity<PowerOfAttorneyType>().HasData(
                new PowerOfAttorneyType { Id = 1, Name = "وکالت کاری" },
                new PowerOfAttorneyType { Id = 2, Name = "وکالت قطعی" }
            );

            builder.Entity<SocialTelegramSettings>()
                .HasKey(s => s.Id);

            builder.Entity<SocialTelegramChannel>()
                .HasIndex(c => c.TelegramChannelId)
                .IsUnique();

            builder.Entity<SocialTelegramMessage>()
                .HasOne(m => m.Channel)
                .WithMany(c => c.Messages)
                .HasForeignKey(m => m.ChannelId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<SocialTelegramMessage>()
                .HasIndex(m => new { m.ChannelId, m.TelegramMessageId })
                .IsUnique();

            builder.Entity<SocialTelegramMessage>()
                .HasIndex(m => m.MessageDate);

            builder.Entity<SocialTelegramSavedSearch>()
                .HasIndex(s => s.Query)
                .IsUnique();
        }
    }
}