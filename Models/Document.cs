using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CarShowroom.Models
{
    /// <summary>Power of attorney (وکالت) for a customer and usually a specific car.</summary>
    /// <summary>Power-of-attorney row: customer + chassis + type and dates.</summary>
    public class Document
    {
        [Key]
        public int Id { get; set; }

        // ---- All original properties ----
        public string? PowerOfAttorneyDuration { get; set; }
        public string? RecipientName { get; set; }
        public string? Description { get; set; }
        public DateTime? DocumentSigningDate { get; set; }
        public DateTime? DocumentDeliveryDate { get; set; }
        public DateTime? DocumentsSendDate { get; set; }

        public DateTime? CreateAt { get; set; } = DateTime.Now;

        public DateTime? UpdateAt { get; set;}

        public DateTime? RegisteredAt { get; set;} 
        // ---------------------------------

        // Foreign key to Customer (using new Id)
        public int CustomerId { get; set; }
        [ForeignKey(nameof(CustomerId))]
        public virtual Customer? Customer { get; set; }

        // Link to Car (by ChassisNumber)
        public string? CarChassisNumber { get; set; }
        [ForeignKey(nameof(CarChassisNumber))]
        public virtual Car? Car { get; set; }

        // Link to PowerOfAttorneyType
        public int? PowerOfAttorneyTypeId { get; set; }
        public virtual PowerOfAttorneyType? PowerOfAttorneyType { get; set; }
    }
}


