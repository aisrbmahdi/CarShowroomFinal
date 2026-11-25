using System;
using System.Collections.Generic;
using System.Linq;

namespace CarShowroom.Models
{
    public class InsightQuery
    {
        public string Range { get; set; } = "1"; // 1 | 3 | 6 | custom
        public string? FromPersian { get; set; }
        public string? ToPersian { get; set; }

        public string CacheKey
            => $"perf:biz-insights:{Range}:{FromPersian ?? ""}:{ToPersian ?? ""}";
    }

    public class InsightNamedCount
    {
        public string Name { get; set; } = string.Empty;
        public int Count { get; set; }
        public double? Extra { get; set; } // e.g. avg dwell days
    }

    public class InsightAgentRow
    {
        public int AgentId { get; set; }
        public string AgentName { get; set; } = string.Empty;
        public int Entries { get; set; }
        public int Exits { get; set; }
        public int Documents { get; set; }
        public int Total => Entries + Exits + Documents;
    }

    public class InsightMonthPair
    {
        public string Label { get; set; } = string.Empty;
        public int Entries { get; set; }
        public int Exits { get; set; }
        public int SellerCustomers { get; set; }
        public int BuyerCustomers { get; set; }
        public double ConversionPct => Entries <= 0 ? 0 : Math.Round(Exits * 100.0 / Entries, 1);
    }

    public class InsightWeekdayCount
    {
        public string DayName { get; set; } = string.Empty;
        public int Entries { get; set; }
        public int Exits { get; set; }
    }

    public class InsightSlowCar
    {
        public string ChassisNumber { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Model { get; set; }
        public int DaysInParking { get; set; }
        public DateTime? EntryDate { get; set; }
    }

    public class InsightHeatCell
    {
        public string AgentName { get; set; } = string.Empty;
        public string ModelName { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    public class InsightAlertItem
    {
        public string Level { get; set; } = "warn";
        public string Title { get; set; } = string.Empty;
        public string Detail { get; set; } = string.Empty;
    }

    public class InsightInactiveCustomer
    {
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string NationalCode { get; set; } = string.Empty;
        public string TypeLabel { get; set; } = string.Empty;
        public DateTime? LastActivity { get; set; }
    }

    public class BusinessInsightsViewModel
    {
        public DateTime GeneratedAt { get; set; } = DateTime.Now;
        public string Range { get; set; } = "6";
        public string RangeLabel { get; set; } = "۶ ماه اخیر";
        public string? FromPersian { get; set; }
        public string? ToPersian { get; set; }
        public DateTime RangeStart { get; set; }
        public DateTime RangeEnd { get; set; }

        public int FunnelEntered { get; set; }
        public int FunnelParked { get; set; }
        public int FunnelSold { get; set; }
        public int FunnelDocumented { get; set; }
        public double FunnelParkedPct => Pct(FunnelParked, FunnelEntered);
        public double FunnelSoldPct => Pct(FunnelSold, FunnelEntered);
        public double FunnelDocumentedPct => Pct(FunnelDocumented, FunnelSold);

        public double AvgParkingDays { get; set; }
        public int SlowParkedCount { get; set; }
        public List<InsightSlowCar> SlowCars { get; set; } = new();

        public int SoldInRange { get; set; }
        public int SoldWithDocument { get; set; }
        public double DocumentCoveragePct => Pct(SoldWithDocument, SoldInRange);
        public double AvgDocDelayDays { get; set; }
        public int DocsWithDelaySample { get; set; }

        public List<InsightNamedCount> TopCarNames { get; set; } = new();
        public List<InsightNamedCount> TopModels { get; set; } = new();
        public List<InsightNamedCount> TopColors { get; set; } = new();
        public List<InsightNamedCount> DwellByName { get; set; } = new();
        public List<InsightNamedCount> DwellByModel { get; set; } = new();

        public List<InsightAgentRow> TopAgents { get; set; } = new();
        public List<InsightAgentRow> AllAgentsForCompare { get; set; } = new();

        public int NewCustomersInRange { get; set; }
        public int RepeatCustomers { get; set; }
        public int SellerCustomersInRange { get; set; }
        public int BuyerCustomersInRange { get; set; }
        public int InactiveCustomersCount { get; set; }
        public List<InsightInactiveCustomer> InactiveCustomers { get; set; } = new();

        public List<InsightMonthPair> Monthly { get; set; } = new();
        public List<InsightWeekdayCount> Weekdays { get; set; } = new();
        public List<InsightHeatCell> AgentModelHeat { get; set; } = new();
        public List<string> HeatAgents { get; set; } = new();
        public List<string> HeatModels { get; set; } = new();
        public List<InsightNamedCount> DocsByAttorneyType { get; set; } = new();
        public List<InsightNamedCount> PlateProvinces { get; set; } = new();

        public double ForecastParkedIn30Days { get; set; }
        public double ForecastParkedIn60Days { get; set; }
        public double ForecastParkedIn90Days { get; set; }
        public double AvgMonthlyNetChange { get; set; }
        public double AvgDailyNetChange { get; set; }
        public int ParkingCapacity { get; set; }
        public int? DaysUntilCapacity { get; set; }
        public double CapacityUtilizationPct => ParkingCapacity <= 0 ? 0 : Math.Round(FunnelParked * 100.0 / ParkingCapacity, 1);
        public List<InsightForecastHorizon> ForecastHorizons { get; set; } = new();

        public string GoalMonthLabel { get; set; } = string.Empty;
        public int GoalPersianYear { get; set; }
        public int GoalPersianMonth { get; set; }
        public List<InsightGoalProgress> Goals { get; set; } = new();
        public int CurrentMonthEntries { get; set; }
        public int CurrentMonthExits { get; set; }
        public int CurrentMonthDocuments { get; set; }

        public List<InsightModelDemand> ModelDemand { get; set; } = new();
        public int DocBacklogCount { get; set; }
        public int DocBacklogForecast30 { get; set; }
        public double DocBacklogGrowthPerMonth { get; set; }

        public List<InsightWhatIfScenario> WhatIfScenarios { get; set; } = new();
        public BusinessPlanEditModel PlanEdit { get; set; } = new();

        public List<InsightAlertItem> Alerts { get; set; } = new();

        // Sparkline series (entries over months)
        public List<int> SparkEntries => Monthly.Select(m => m.Entries).ToList();
        public List<int> SparkExits => Monthly.Select(m => m.Exits).ToList();
        public List<int> SparkConversion => Monthly.Select(m => (int)Math.Round(m.ConversionPct)).ToList();

        public int MaxMonthlyEntries => Max(Monthly, m => m.Entries);
        public int MaxMonthlyExits => Max(Monthly, m => m.Exits);
        public int MaxTopCars => Max(TopCarNames, x => x.Count);
        public int MaxTopModels => Max(TopModels, x => x.Count);
        public int MaxTopColors => Max(TopColors, x => x.Count);
        public int MaxTopAgents => Max(TopAgents, x => x.Total);
        public int MaxMonthlySellers => Max(Monthly, m => m.SellerCustomers);
        public int MaxMonthlyBuyers => Max(Monthly, m => m.BuyerCustomers);
        public int MaxWeekday => Math.Max(Max(Weekdays, w => w.Entries), Max(Weekdays, w => w.Exits));
        public int MaxHeat => Max(AgentModelHeat, h => h.Count);
        public int MaxProvince => Max(PlateProvinces, p => p.Count);

        private static double Pct(int part, int whole)
            => whole <= 0 ? 0 : Math.Round(part * 100.0 / whole, 1);

        private static int Max<T>(List<T> list, Func<T, int> sel)
        {
            var max = 0;
            foreach (var item in list)
            {
                var v = sel(item);
                if (v > max) max = v;
            }
            return max <= 0 ? 1 : max;
        }
    }
}
