using System.ComponentModel.DataAnnotations;

namespace CarShowroom.Domain.Entities
{
    public enum CustomerType
    {
        [Display(Name = "فروشنده")]
        Seller = 1,

        [Display(Name = "خریدار")]
        Buyer = 2
    }

    /// <summary>Seller or buyer. National code is indexed but not unique (repeat visits allowed).</summary>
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

        [StringLength(50)]
        public string? CarChassisNumber { get; set; }

        public DateTime? CreateAt { get; set; } = DateTime.Now;

        public DateTime? UpdateAt { get; set; }

        [Display(Name = "تاریخ خرید")]
        public DateTime? BuyAt { get; set; }

        [Display(Name = "نوع مشتری")]
        public CustomerType Type { get; set; } = CustomerType.Seller;

        public virtual Car? Car { get; set; }

        public virtual ICollection<CustomerCar> CustomerCars { get; set; } = new List<CustomerCar>();

        public virtual ICollection<Document>? Documents { get; set; }

        public string FullName => $"{FirstName} {LastName}";

        public List<Car> AllCars
        {
            get
            {
                var cars = new List<Car>();

                if (Car != null)
                    cars.Add(Car);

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

        public bool HasCar(string chassisNumber)
        {
            if (CarChassisNumber == chassisNumber)
                return true;

            if (CustomerCars != null)
                return CustomerCars.Any(cc => cc.CarChassisNumber == chassisNumber);

            return false;
        }
    }
}
