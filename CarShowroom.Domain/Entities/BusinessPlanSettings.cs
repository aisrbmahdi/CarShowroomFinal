using System.ComponentModel.DataAnnotations;

namespace CarShowroom.Domain.Entities
{
    /// <summary>Singleton-style business plan targets and parking capacity (one active row).</summary>
    public class BusinessPlanSettings
    {
        public int Id { get; set; } = 1;

        [Range(0, 100000)]
        public int ParkingCapacity { get; set; }

        [Range(0, 1000000)]
        public int TargetEntries { get; set; }

        [Range(0, 1000000)]
        public int TargetExits { get; set; }

        [Range(0, 1000000)]
        public int TargetDocuments { get; set; }

        public int PersianYear { get; set; }
        public int PersianMonth { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }
}
