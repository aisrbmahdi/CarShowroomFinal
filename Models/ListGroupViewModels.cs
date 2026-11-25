namespace CarShowroom.Models
{
    /// <summary>One list card for a person; siblings load on expand via AJAX.</summary>
    public class CarPersonGroup
    {
        public string Key { get; set; } = string.Empty;
        public string OwnerDisplay { get; set; } = "—";
        public Car Primary { get; set; } = null!;
        public int TotalCount { get; set; } = 1;
        public bool IsMulti => TotalCount > 1;
        public int MoreCount => Math.Max(0, TotalCount - 1);
    }

    /// <summary>One list card for a national code; siblings load on expand via AJAX.</summary>
    public class DocumentPersonGroup
    {
        public string Key { get; set; } = string.Empty;
        public string NationalCode { get; set; } = "—";
        public string CustomerName { get; set; } = "—";
        public Document Primary { get; set; } = null!;
        public int TotalCount { get; set; } = 1;
        public bool IsMulti => TotalCount > 1;
        public int MoreCount => Math.Max(0, TotalCount - 1);
    }

    /// <summary>One list card for a national code; sibling customer roles load on expand.</summary>
    public class CustomerPersonGroup
    {
        public string Key { get; set; } = string.Empty;
        public string NationalCode { get; set; } = "—";
        public string CustomerName { get; set; } = "—";
        public Customer Primary { get; set; } = null!;
        public int TotalCount { get; set; } = 1;
        public bool IsMulti => TotalCount > 1;
        public int MoreCount => Math.Max(0, TotalCount - 1);
    }

    /// <summary>One car linked to a person (by national code), with purchase/relation context.</summary>
    public class CustomerLinkedCarItem
    {
        public Car Car { get; set; } = null!;
        public string RelationLabel { get; set; } = "نامشخص";
        public DateTime? BuyAt { get; set; }
        public DateTime? RegisteredAt { get; set; }
        public int CustomerId { get; set; }
        public CustomerType CustomerType { get; set; }
    }
}
