namespace CarShowroom.Models
{
    /// <summary>پارکینگ (id 1) or خروج از پارکینگ (id 2).</summary>
    /// <summary>Parking status lookup: پارکینگ (1) or خروج از پارکینگ (2).</summary>
    public class CarPosition
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;

        public DateTime? CreateAt { get; set; } = DateTime.Now;

        public DateTime? UpdateAt { get; set; }
    }
}