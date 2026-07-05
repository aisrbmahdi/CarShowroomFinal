using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using CarShowroom.Models;

namespace CarShowroom.Data
{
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


        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // ==================== CAR CONFIGURATION ====================

            // Car → Agent (Many-to-One)
            builder.Entity<Car>()
                .HasOne(c => c.Agent)
                .WithMany()  // Agent doesn't have a collection of Cars
                .HasForeignKey(c => c.AgentId)
                .OnDelete(DeleteBehavior.SetNull);

            // Car → CarPosition (Many-to-One)
            builder.Entity<Car>()
                .HasOne(c => c.CarPosition)
                .WithMany()  // CarPosition doesn't have a collection of Cars
                .HasForeignKey(c => c.CarPositionId)
                .OnDelete(DeleteBehavior.SetNull);

            // Car → Customer (One-to-One)
            // Each Car can be owned by at most one Customer
            // Each Customer can own at most one Car
            builder.Entity<Car>()
                .HasOne(c => c.Customer)
                .WithOne(c => c.Car)  // Customer has one Car
                .HasForeignKey<Customer>(c => c.CarChassisNumber)  // Foreign key is on Customer
                .HasPrincipalKey<Car>(c => c.ChassisNumber)  // Primary key is on Car
                .OnDelete(DeleteBehavior.SetNull);  // If Car is deleted, set Customer.CarChassisNumber to null

            // ==================== CUSTOMER CONFIGURATION ====================

            // REMOVE OR COMMENT OUT THIS BLOCK:
            // Customer has a unique NationalCode
            // builder.Entity<Customer>()
            //     .HasIndex(c => c.NationalCode)
            //     .IsUnique();

            // Keep this one - it's for the CarChassisNumber foreign key
            builder.Entity<Customer>()
                .HasIndex(c => c.CarChassisNumber)
                .IsUnique()
                .HasFilter("[CarChassisNumber] IS NOT NULL");  // Only enforce uniqueness for non-null values

            // ==================== DOCUMENT CONFIGURATION ====================

            // Document → Customer (Many-to-One)
            builder.Entity<Document>()
                .HasOne(d => d.Customer)
                .WithMany(c => c.Documents)  // Customer has many Documents
                .HasForeignKey(d => d.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);  // Prevent deletion of Customer if Documents exist

            // Document → Car (Many-to-One)
            builder.Entity<Document>()
                .HasOne(d => d.Car)
                .WithMany()  // Car doesn't have a collection of Documents
                .HasForeignKey(d => d.CarChassisNumber)
                .HasPrincipalKey(c => c.ChassisNumber)
                .OnDelete(DeleteBehavior.Restrict);  // Prevent deletion of Car if Documents exist

            // Document → PowerOfAttorneyType (Many-to-One)
            builder.Entity<Document>()
                .HasOne(d => d.PowerOfAttorneyType)
                .WithMany()  // PowerOfAttorneyType doesn't have a collection of Documents
                .HasForeignKey(d => d.PowerOfAttorneyTypeId)
                .OnDelete(DeleteBehavior.Restrict);  // Prevent deletion of PowerOfAttorneyType if Documents exist

            // ==================== AGENT CONFIGURATION ====================
            // Agent has unique Name (optional)
            builder.Entity<Agent>()
                .HasIndex(a => a.Name)
                .IsUnique();

            // ==================== CAR POSITION CONFIGURATION ====================
            // CarPosition has unique Name (optional)
            builder.Entity<CarPosition>()
                .HasIndex(cp => cp.Name)
                .IsUnique();

            // ==================== POWER OF ATTORNEY TYPE CONFIGURATION ====================
            // PowerOfAttorneyType has unique Name (optional)
            builder.Entity<PowerOfAttorneyType>()
                .HasIndex(p => p.Name)
                .IsUnique();

            // ==================== SEED DATA (Optional) ====================

            // Seed default CarPositions if they don't exist
            builder.Entity<CarPosition>().HasData(
                new CarPosition { Id = 1, Name = "پارکینگ" },
                new CarPosition { Id = 2, Name = "خروج از پارکینگ" }
            );

            // Seed default PowerOfAttorneyTypes if they don't exist
            builder.Entity<PowerOfAttorneyType>().HasData(
                new PowerOfAttorneyType { Id = 1, Name = "وکالت رسمی" },
                new PowerOfAttorneyType { Id = 2, Name = "وکالت قطعی" }
            );
        }
    }
}