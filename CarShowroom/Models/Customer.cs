using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CarShowroom.Models
{
    public class Customer
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [StringLength(10, MinimumLength = 10)]
        public string NationalCode { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string FirstName { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string LastName { get; set; } = string.Empty;

        [Required]
        [StringLength(11)]
        public string PhoneNumber { get; set; } = string.Empty;

        [StringLength(11)]
        public string? LandlinePhone { get; set; }

        // New Address field
        [StringLength(200)]
        [Display(Name = "آدرس")]
        public string? Address { get; set; }

        // Foreign key to Car
        public string? CarChassisNumber { get; set; }

        public DateTime? CreateAt { get; set; } = DateTime.Now;

        public DateTime? UpdateAt { get; set; }

        [Display(Name = "تاریخ خرید")]
        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
        public DateTime? BuyAt { get; set; }

        // Navigation property - one customer can have one car
        [ForeignKey("CarChassisNumber")]
        public virtual Car? Car { get; set; }

        // Navigation property - one customer can have many documents
        public virtual ICollection<Document>? Documents { get; set; }

        // Full name property for display
        [NotMapped]
        public string FullName => $"{FirstName} {LastName}";
    }
}