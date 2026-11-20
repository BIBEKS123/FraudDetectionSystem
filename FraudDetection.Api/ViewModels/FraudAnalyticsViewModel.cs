namespace FraudDetection.Api.ViewModels
{
    public class FraudAnalyticsViewModel
    {
        public int TotalTransactions { get; set; }
        public int FraudTransactions { get; set; }
        public int SafeTransactions { get; set; }

        public decimal FraudAmount { get; set; }

        public int LowRiskCount { get; set; }
        public int MediumRiskCount { get; set; }
        public int HighRiskCount { get; set; }

        public List<string> RiskLabels { get; set; } = new();
        public List<int> RiskValues { get; set; } = new();

        public List<string> DailyLabels { get; set; } = new();
        public List<int> DailyFraudCounts { get; set; } = new();
        public List<int> DailySafeCounts { get; set; } = new();

        public List<string> TypeLabels { get; set; } = new();
        public List<int> TypeFraudCounts { get; set; } = new();
        public List<int> TypeSafeCounts { get; set; } = new();
    }
}
