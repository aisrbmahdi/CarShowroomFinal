namespace CarShowroom.Models
{
    /// <summary>Broker / intermediary shown on a car.</summary>
    /// <summary>Broker / intermediary shown on a car.</summary>
    public class Agent
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public DateTime? CreateAt { get; set; } = DateTime.Now;
        public DateTime? UpdateAt { get; set; }
    }
}