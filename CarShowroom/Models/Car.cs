using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CarShowroom.Models
{
    public class Car
    {
        [Key]
        [StringLength(50)]
        public string ChassisNumber { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;

        [StringLength(50)]
        public string? LicensePlate { get; set; }

        [StringLength(10)]
        public string? Model { get; set; }

        public DateTime? EntryDate { get; set; }

        [StringLength(30)]
        public string? Color { get; set; }

        [StringLength(100)]
        public string? Owner { get; set; }

        public DateTime? CreateAt { get; set; } = DateTime.Now;

        public DateTime? UpdateAt { get; set;}

        public DateTime? SoldAt { get; set;}

        // Foreign keys
        public int? AgentId { get; set; }

        public int? CarPositionId { get; set; }

        // NEW: Foreign key to Customer (for one-to-many)
        public int? CustomerId { get; set; }

        // Navigation properties
        [ForeignKey("AgentId")]
        public virtual Agent? Agent { get; set; }

        [ForeignKey("CarPositionId")]
        public virtual CarPosition? CarPosition { get; set; }

        // NEW: Navigation property - many cars can belong to one customer
        [ForeignKey("CustomerId")]
        public virtual Customer? Customer { get; set; }
    }
}