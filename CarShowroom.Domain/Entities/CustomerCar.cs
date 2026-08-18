using System.ComponentModel.DataAnnotations;

namespace CarShowroom.Domain.Entities
{
    /// <summary>Link between a customer and a car as Seller or Buyer (many-to-many).</summary>
    public class CustomerCar
    {
        public int Id { get; set; }

        public int CustomerId { get; set; }

        [StringLength(50)]
        public string CarChassisNumber { get; set; } = string.Empty;

        [StringLength(20)]
        public string RelationType { get; set; } = string.Empty;

        public DateTime? AssignedAt { get; set; } = DateTime.Now;

        public virtual Customer Customer { get; set; } = null!;

        public virtual Car Car { get; set; } = null!;
    }
}
