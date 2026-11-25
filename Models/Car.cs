using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CarShowroom.Models
{
    /// <summary>Showroom car. Primary key is the chassis number.</summary>
    /// <summary>
    /// Inventory vehicle. Primary key is chassis number.
    /// Position 1 = in parking, 2 = exited; SoldAt is set on exit.
    /// </summary>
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

        public DateTime? UpdateAt { get; set; }

        public DateTime? SoldAt { get; set; }

        // ===== فیلدهای قدیمی (برای داده‌های قبلی - One-to-One) =====
        public int? CustomerId { get; set; }

        // Foreign keys
        public int? AgentId { get; set; }

        public int? CarPositionId { get; set; }

        // ===== رابطه قدیمی One-to-One (برای داده‌های قبلی) =====
        [ForeignKey("CustomerId")]
        public virtual Customer? Customer { get; set; }

        // Navigation properties
        [ForeignKey("AgentId")]
        public virtual Agent? Agent { get; set; }

        [ForeignKey("CarPositionId")]
        public virtual CarPosition? CarPosition { get; set; }

        // ===== رابطه جدید Many-to-Many =====
        public virtual ICollection<CustomerCar> CustomerCars { get; set; } = new List<CustomerCar>();

        // ===== متدهای کمکی =====

        /// <summary>
        /// دریافت تمام مشتریان مرتبط با خودرو (از هر دو منبع)
        /// </summary>
        [NotMapped]
        public List<Customer> AllCustomers
        {
            get
            {
                var customers = new List<Customer>();

                // مشتری از رابطه قدیمی (One-to-One)
                if (Customer != null)
                    customers.Add(Customer);

                // مشتریان از رابطه جدید (Many-to-Many)
                if (CustomerCars != null)
                {
                    foreach (var cc in CustomerCars)
                    {
                        if (cc.Customer != null && !customers.Any(c => c.Id == cc.Customer.Id))
                            customers.Add(cc.Customer);
                    }
                }

                return customers;
            }
        }

        /// <summary>
        /// بررسی اینکه آیا خودرو به این مشتری تعلق دارد (از هر دو منبع)
        /// </summary>
        public bool BelongsToCustomer(int customerId)
        {
            // بررسی در رابطه قدیمی
            if (CustomerId == customerId)
                return true;

            // بررسی در رابطه جدید
            if (CustomerCars != null)
            {
                return CustomerCars.Any(cc => cc.CustomerId == customerId);
            }

            return false;
        }

        /// <summary>
        /// دریافت نوع رابطه با مشتری (Seller/Buyer)
        /// </summary>
        public string GetRelationType(int customerId)
        {
            // بررسی در رابطه جدید
            if (CustomerCars != null)
            {
                var relation = CustomerCars.FirstOrDefault(cc => cc.CustomerId == customerId);
                if (relation != null)
                    return relation.RelationType;
            }

            // اگر در رابطه قدیمی باشد و مشتری وجود داشته باشد
            if (CustomerId == customerId && Customer != null)
            {
                return Customer.Type == CustomerType.Seller ? "Seller" : "Buyer";
            }

            return "";
        }
    }
}