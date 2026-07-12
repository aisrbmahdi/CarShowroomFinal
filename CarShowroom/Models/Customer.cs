using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CarShowroom.Models
{


    public enum CustomerType
    {
        [Display(Name = "خریدار")]
        Seller = 1,

        [Display(Name = "فروشنده")]
        Buyer = 2
    }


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

        [StringLength(200)]
        [Display(Name = "آدرس")]
        public string? Address { get; set; }

        public string? CarChassisNumber { get; set; }

        [Display(Name = "نوع مشتری")]
        public CustomerType Type { get; set; } = CustomerType.Seller;

        public DateTime? CreateAt { get; set; } = DateTime.Now;

        public DateTime? UpdateAt { get; set; }

        [Display(Name = "تاریخ خرید")]
        public DateTime? BuyAt { get; set; }

        [ForeignKey("CarChassisNumber")]
        public virtual Car? Car { get; set; }

        public virtual ICollection<Document>? Documents { get; set; }

        [NotMapped]
        public string FullName => $"{FirstName} {LastName}";
    }
}