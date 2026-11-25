using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CarShowroom.Models
{
    public enum CustomerType
    {
        [Display(Name = "فروشنده")]
        Seller = 1,

        [Display(Name = "خریدار")]
        Buyer = 2
    }

    /// <summary>Seller or buyer. National code is indexed but not unique (repeat visits allowed).</summary>
    /// <summary>Seller or buyer. National code is indexed but not unique (repeat visits).</summary>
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

        // ===== فیلدهای قدیمی (برای داده‌های قبلی - One-to-One) =====
        [StringLength(50)]
        public string? CarChassisNumber { get; set; }

        public DateTime? CreateAt { get; set; } = DateTime.Now;

        public DateTime? UpdateAt { get; set; }

        [Display(Name = "تاریخ خرید")]
        public DateTime? BuyAt { get; set; }

        [Display(Name = "نوع مشتری")]
        public CustomerType Type { get; set; } = CustomerType.Seller;

        // ===== رابطه قدیمی One-to-One (برای داده‌های قبلی) =====
        [ForeignKey("CarChassisNumber")]
        public virtual Car? Car { get; set; }

        // ===== رابطه جدید Many-to-Many =====
        public virtual ICollection<CustomerCar> CustomerCars { get; set; } = new List<CustomerCar>();

        public virtual ICollection<Document>? Documents { get; set; }

        [NotMapped]
        public string FullName => $"{FirstName} {LastName}";

        // ===== متدهای کمکی =====

        /// <summary>
        /// دریافت تمام خودروهای مرتبط با مشتری (از هر دو منبع)
        /// </summary>
        [NotMapped]
        public List<Car> AllCars
        {
            get
            {
                var cars = new List<Car>();

                // خودرو از رابطه قدیمی (One-to-One)
                if (Car != null)
                    cars.Add(Car);

                // خودروها از رابطه جدید (Many-to-Many)
                if (CustomerCars != null)
                {
                    foreach (var cc in CustomerCars)
                    {
                        if (cc.Car != null && !cars.Any(c => c.ChassisNumber == cc.Car.ChassisNumber))
                            cars.Add(cc.Car);
                    }
                }

                return cars;
            }
        }

        /// <summary>
        /// بررسی اینکه آیا مشتری این خودرو را دارد (از هر دو منبع)
        /// </summary>
        public bool HasCar(string chassisNumber)
        {
            // بررسی در رابطه قدیمی
            if (CarChassisNumber == chassisNumber)
                return true;

            // بررسی در رابطه جدید
            if (CustomerCars != null)
            {
                return CustomerCars.Any(cc => cc.CarChassisNumber == chassisNumber);
            }

            return false;
        }
    }
}