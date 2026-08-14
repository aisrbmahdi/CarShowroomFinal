using System;
using System.Collections.Generic;

namespace CarShowroom.Models
{
    /// <summary>One month on a dashboard bar chart.</summary>
    public class DashboardMonthPoint
    {
        public string Label { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    public class DashboardActivityItem
    {
        public string Kind { get; set; } = string.Empty; // car, sold, document, customer, note
        public string Title { get; set; } = string.Empty;
        public string Subtitle { get; set; } = string.Empty;
        public DateTime At { get; set; }
        public string? Url { get; set; }
    }

    public class DashboardAlertItem
    {
        public string Level { get; set; } = "warn"; // danger, warn, info
        public string Icon { get; set; } = "bi-exclamation-triangle";
        public string Title { get; set; } = string.Empty;
        public string Detail { get; set; } = string.Empty;
        public string? Url { get; set; }
        public int Count { get; set; }
    }

    /// <summary>Home dashboard totals, charts, recent activity, and alerts.</summary>
    public class DashboardViewModel
    {
        public DateTime GeneratedAt { get; set; } = DateTime.Now;
        public string ThisMonthLabel { get; set; } = string.Empty;
        public string LastMonthLabel { get; set; } = string.Empty;

        public int TotalCars { get; set; }
        public int ParkedCars { get; set; }
        public int SoldCars { get; set; }
        public int TotalCustomers { get; set; }
        public int SellerCustomers { get; set; }
        public int BuyerCustomers { get; set; }
        public int TotalDocuments { get; set; }
        public int TodayNotesCount { get; set; }

        public int CarsEnteredThisMonth { get; set; }
        public int CarsSoldThisMonth { get; set; }
        public int DocumentsThisMonth { get; set; }
        public int CustomersThisMonth { get; set; }

        public int CarsEnteredLastMonth { get; set; }
        public int CarsSoldLastMonth { get; set; }
        public int DocumentsLastMonth { get; set; }
        public int CustomersLastMonth { get; set; }

        public int OverdueNotesCount { get; set; }
        public int LongParkedCarsCount { get; set; }
        public int SoldWithoutDocumentCount { get; set; }

        public List<DashboardMonthPoint> MonthlyEntries { get; set; } = new();
        public List<DashboardMonthPoint> MonthlySold { get; set; } = new();
        public List<DashboardMonthPoint> MonthlyDocuments { get; set; } = new();
        public List<DashboardActivityItem> RecentActivity { get; set; } = new();
        public List<DashboardAlertItem> Alerts { get; set; } = new();

        public double ParkingPercent => Pct(ParkedCars, TotalCars);
        public double SoldPercent => Pct(SoldCars, TotalCars);
        public double DocumentCoveragePercent => Pct(TotalDocuments, TotalCars);
        public double SellerPercent => Pct(SellerCustomers, TotalCustomers);
        public double BuyerPercent => Pct(BuyerCustomers, TotalCustomers);

        public double EntriesMonthChangePercent => ChangePct(CarsEnteredThisMonth, CarsEnteredLastMonth);
        public double SoldMonthChangePercent => ChangePct(CarsSoldThisMonth, CarsSoldLastMonth);
        public double DocumentsMonthChangePercent => ChangePct(DocumentsThisMonth, DocumentsLastMonth);
        public double CustomersMonthChangePercent => ChangePct(CustomersThisMonth, CustomersLastMonth);

        public int MaxMonthlyEntries => MaxOf(MonthlyEntries);
        public int MaxMonthlySold => MaxOf(MonthlySold);
        public int MaxMonthlyDocuments => MaxOf(MonthlyDocuments);

        private static double Pct(int part, int whole)
            => whole <= 0 ? 0 : Math.Round(part * 100.0 / whole, 1);

        private static double ChangePct(int current, int previous)
        {
            if (previous <= 0) return current > 0 ? 100 : 0;
            return Math.Round((current - previous) * 100.0 / previous, 1);
        }

        private static int MaxOf(List<DashboardMonthPoint> points)
        {
            var max = 0;
            foreach (var p in points)
                if (p.Count > max) max = p.Count;
            return max <= 0 ? 1 : max;
        }
    }
}
