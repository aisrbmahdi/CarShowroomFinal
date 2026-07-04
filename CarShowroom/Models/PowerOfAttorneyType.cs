namespace CarShowroom.Models
{
    public class PowerOfAttorneyType
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;

        public DateTime? CreateAt { get; set; } = DateTime.Now;

        public DateTime? UpdateAt { get; set; }
    }
}