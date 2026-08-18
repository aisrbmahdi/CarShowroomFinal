using System;
using System.Collections.Generic;

namespace CarShowroom.Models
{
    /// <summary>ML prediction dashboard: dwell-time estimates and 30-day outlook.</summary>
    public class MlPredictionsViewModel
    {
        public bool IsReady { get; set; }
        public bool IsTraining { get; set; }
        public string? StatusMessage { get; set; }
        public DateTime? TrainedAt { get; set; }
        public int TrainSampleSize { get; set; }
        public int SeriesDays { get; set; }

        public double? DwellMaeDays { get; set; }
        public double? SaleAuc { get; set; }
        public double? SaleAccuracy { get; set; }

        public List<MlParkedRiskItem> HighRiskParked { get; set; } = new();
        public List<MlDailyForecastPoint> EntryForecast { get; set; } = new();
        public List<MlDailyForecastPoint> ExitForecast { get; set; } = new();
        public List<MlDailyForecastPoint> HistoryEntries { get; set; } = new();
        public List<MlDailyForecastPoint> HistoryExits { get; set; } = new();

        public double ForecastEntriesNext30 { get; set; }
        public double ForecastExitsNext30 { get; set; }
        public double ForecastNetParkedDelta30 { get; set; }
        public int CurrentParked { get; set; }
        public double ForecastParkedIn30 { get; set; }

        public MlWhatIfForm WhatIf { get; set; } = new();
        public MlWhatIfResult? WhatIfResult { get; set; }

        /// <summary>کارگزاران با بیشترین خودرو (همهٔ مساوی‌ها)</summary>
        public List<MlAgentStatItem> TopAgentsAtPeak { get; set; } = new();
        public List<MlAgentStatItem> TopAgentsByCars { get; set; } = new();

        public List<MlOwnerStatItem> TopOwnersAtPeak { get; set; } = new();
        public List<MlOwnerStatItem> TopOwnersByCars { get; set; } = new();

        public List<MlCarSalesStatItem> TopSellingCars { get; set; } = new();
        public List<MlCarSalesStatItem> LeastSellingCars { get; set; } = new();
    }

    public class MlOwnerStatItem
    {
        public string OwnerName { get; set; } = string.Empty;
        public int TotalCars { get; set; }
        public int CurrentlyParked { get; set; }
    }

    public class MlCarSalesStatItem
    {
        public string Name { get; set; } = string.Empty;
        public int SalesCount { get; set; }
        public int EntryCount { get; set; }
        public double ConversionPct => EntryCount <= 0 ? 0 : Math.Round(SalesCount * 100.0 / EntryCount, 1);
    }

    public class MlAgentStatItem
    {
        public int AgentId { get; set; }
        public string AgentName { get; set; } = string.Empty;
        public int TotalCars { get; set; }
        public int CurrentlyParked { get; set; }
    }

    public class MlParkedRiskItem
    {
        public string ChassisNumber { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Model { get; set; }
        public string? Color { get; set; }
        public int DaysAlreadyParked { get; set; }
        public float PredictedTotalDwellDays { get; set; }
        public float PredictedRemainingDays { get; set; }
        public float SaleProb30Days { get; set; }
    }

    public class MlDailyForecastPoint
    {
        public DateTime Date { get; set; }
        public string Label { get; set; } = string.Empty;
        public float Value { get; set; }
        public float? Lower { get; set; }
        public float? Upper { get; set; }
    }

    public class MlWhatIfForm
    {
        public string Name { get; set; } = string.Empty;
        public string? Model { get; set; }
        public string? Color { get; set; }
        public int? AgentId { get; set; }
        public List<SelectOption> Agents { get; set; } = new();
    }

    public class SelectOption
    {
        public string Text { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
    }

    public class MlWhatIfResult
    {
        public float PredictedDwellDays { get; set; }
        public float SaleProb30Days { get; set; }
        public string Summary { get; set; } = string.Empty;
    }
}
