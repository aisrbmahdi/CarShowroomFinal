using CarShowroom.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace CarShowroom.Application.Abstractions
{
    /// <summary>Persistence port. Implemented by EF Core in Infrastructure.</summary>
    public interface IApplicationDbContext
    {
        DbSet<Car> Cars { get; }
        DbSet<Customer> Customers { get; }
        DbSet<Document> Documents { get; }
        DbSet<Agent> Agents { get; }
        DbSet<CarPosition> CarPositions { get; }
        DbSet<PowerOfAttorneyType> PowerOfAttorneyTypes { get; }
        DbSet<Note> Notes { get; }
        DbSet<CustomerCar> CustomerCars { get; }
        DbSet<BusinessPlanSettings> BusinessPlanSettings { get; }
        DbSet<EntertainmentUserStats> EntertainmentUserStats { get; }
        DbSet<EntertainmentScoreLog> EntertainmentScoreLogs { get; }
        DbSet<SocialTelegramSettings> SocialTelegramSettings { get; }
        DbSet<SocialTelegramChannel> SocialTelegramChannels { get; }
        DbSet<SocialTelegramMessage> SocialTelegramMessages { get; }
        DbSet<SocialTelegramSavedSearch> SocialTelegramSavedSearches { get; }

        EntityEntry Add(object entity);
        EntityEntry Update(object entity);
        EntityEntry Entry(object entity);
        Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    }
}
