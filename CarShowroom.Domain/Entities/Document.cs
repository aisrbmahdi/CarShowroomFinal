using System.ComponentModel.DataAnnotations;

namespace CarShowroom.Domain.Entities
{
    /// <summary>Power-of-attorney row: customer + chassis + type and dates.</summary>
    public class Document
    {
        [Key]
        public int Id { get; set; }

        public string? PowerOfAttorneyDuration { get; set; }
        public string? RecipientName { get; set; }
        public string? Description { get; set; }
        public DateTime? DocumentSigningDate { get; set; }
        public DateTime? DocumentDeliveryDate { get; set; }
        public DateTime? DocumentsSendDate { get; set; }

        public DateTime? CreateAt { get; set; } = DateTime.Now;

        public DateTime? UpdateAt { get; set; }

        public DateTime? RegisteredAt { get; set; }

        public int CustomerId { get; set; }
        public virtual Customer? Customer { get; set; }

        public string? CarChassisNumber { get; set; }
        public virtual Car? Car { get; set; }

        public int? PowerOfAttorneyTypeId { get; set; }
        public virtual PowerOfAttorneyType? PowerOfAttorneyType { get; set; }
    }
}
