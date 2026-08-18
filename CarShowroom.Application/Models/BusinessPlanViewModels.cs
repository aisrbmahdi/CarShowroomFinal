using System;

namespace CarShowroom.Models
{
    public class BusinessPlanEditModel
    {
        public int ParkingCapacity { get; set; }
        public int TargetEntries { get; set; }
        public int TargetExits { get; set; }
        public int TargetDocuments { get; set; }
        public string? Range { get; set; }
        public string? From { get; set; }
        public string? To { get; set; }
    }

    public class InsightGoalProgress
    {
        public string Label { get; set; } = string.Empty;
        public int Target { get; set; }
        public int Actual { get; set; }
        public double Pct => Target <= 0 ? 0 : Math.Round(Actual * 100.0 / Target, 1);
        public string Status => Target <= 0 ? "none" : Pct >= 100 ? "ok" : Pct >= 70 ? "warn" : "low";
    }

    public class InsightForecastHorizon
    {
        public int Days { get; set; }
        public string Label { get; set; } = string.Empty;
        public double Realistic { get; set; }
        public double Optimistic { get; set; }
        public double Pessimistic { get; set; }
        public bool OverCapacity { get; set; }
        public int? DaysUntilCapacity { get; set; }
    }

    public class InsightModelDemand
    {
        public string Model { get; set; } = string.Empty;
        public int RecentEntries { get; set; }
        public int ForecastNextMonth { get; set; }
        public double TrendPct { get; set; }
    }

    public class InsightWhatIfScenario
    {
        public string Label { get; set; } = string.Empty;
        public double ExitChangePct { get; set; }
        public double ParkedIn30 { get; set; }
        public double ParkedIn60 { get; set; }
        public double ParkedIn90 { get; set; }
        public bool OverCapacity30 { get; set; }
    }
}
