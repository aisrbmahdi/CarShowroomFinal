using System.ComponentModel.DataAnnotations;

namespace CarShowroom.Domain.Entities
{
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

        public int? CustomerId { get; set; }

        public int? AgentId { get; set; }

        public int? CarPositionId { get; set; }

        public virtual Customer? Customer { get; set; }

        public virtual Agent? Agent { get; set; }

        public virtual CarPosition? CarPosition { get; set; }

        public virtual ICollection<CustomerCar> CustomerCars { get; set; } = new List<CustomerCar>();

        public List<Customer> AllCustomers
        {
            get
            {
                var customers = new List<Customer>();

                if (Customer != null)
                    customers.Add(Customer);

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

        public bool BelongsToCustomer(int customerId)
        {
            if (CustomerId == customerId)
                return true;

            if (CustomerCars != null)
                return CustomerCars.Any(cc => cc.CustomerId == customerId);

            return false;
        }

        public string GetRelationType(int customerId)
        {
            if (CustomerCars != null)
            {
                var relation = CustomerCars.FirstOrDefault(cc => cc.CustomerId == customerId);
                if (relation != null)
                    return relation.RelationType;
            }

            if (CustomerId == customerId && Customer != null)
                return Customer.Type == CustomerType.Seller ? "Seller" : "Buyer";

            return "";
        }
    }
}
