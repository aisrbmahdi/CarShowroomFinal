using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CarShowroom.Models
{
    public class CustomerCar
    {
        public int Id { get; set; }

        public int CustomerId { get; set; }

        [StringLength(50)]
        public string CarChassisNumber { get; set; } = string.Empty;

        // نوع رابطه: Seller یا Buyer
        [StringLength(20)]
        public string RelationType { get; set; } = string.Empty; // "Seller" یا "Buyer"

        public DateTime? AssignedAt { get; set; } = DateTime.Now;

        // Navigation properties
        [ForeignKey("CustomerId")]
        public virtual Customer Customer { get; set; } = null!;

        [ForeignKey("CarChassisNumber")]
        public virtual Car Car { get; set; } = null!;
    }
}