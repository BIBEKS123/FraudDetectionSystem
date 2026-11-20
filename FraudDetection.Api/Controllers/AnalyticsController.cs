using FraudDetection.Api.Data;
using FraudDetection.Api.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FraudDetection.Api.Controllers
{
    public class AnalyticsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AnalyticsController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var model = new FraudAnalyticsViewModel();

            var transactions = _context.Transactions.AsNoTracking();

            // Overall statistics
            model.TotalTransactions =
                await transactions.CountAsync();

            model.FraudTransactions =
                await transactions.CountAsync(t => t.IsFraud);

            model.SafeTransactions =
                model.TotalTransactions - model.FraudTransactions;

            model.FraudAmount =
                await transactions
                    .Where(t => t.IsFraud)
                    .SumAsync(t => (decimal?)t.Amount) ?? 0;

            // Risk distribution
            model.LowRiskCount =
                await transactions.CountAsync(t => t.RiskScore < 30);

            model.MediumRiskCount =
                await transactions.CountAsync(t =>
                    t.RiskScore >= 30 && t.RiskScore < 60);

            model.HighRiskCount =
                await transactions.CountAsync(t => t.RiskScore >= 60);

            model.RiskLabels = new List<string>
            {
                "Low Risk",
                "Medium Risk",
                "High Risk"
            };

            model.RiskValues = new List<int>
            {
                model.LowRiskCount,
                model.MediumRiskCount,
                model.HighRiskCount
            };

            // Transaction type analysis
            var typeData = await transactions
                .GroupBy(t => t.TransactionType)
                .Select(g => new
                {
                    Type = g.Key,
                    Fraud = g.Count(t => t.IsFraud),
                    Safe = g.Count(t => !t.IsFraud)
                })
                .OrderByDescending(x => x.Fraud)
                .Take(6)
                .ToListAsync();

            model.TypeLabels =
                typeData.Select(x => x.Type).ToList();

            model.TypeFraudCounts =
                typeData.Select(x => x.Fraud).ToList();

            model.TypeSafeCounts =
                typeData.Select(x => x.Safe).ToList();

            // Last 7 days analysis
            DateTime today = DateTime.Today;
            DateTime startDate = today.AddDays(-6);
            DateTime endDate = today.AddDays(1);

            var dailyData = await transactions
                .Where(t =>
                    t.TransactionDate >= startDate &&
                    t.TransactionDate < endDate)
                .GroupBy(t => t.TransactionDate.Date)
                .Select(g => new
                {
                    Date = g.Key,
                    Fraud = g.Count(t => t.IsFraud),
                    Safe = g.Count(t => !t.IsFraud)
                })
                .ToListAsync();

            for (int i = 0; i < 7; i++)
            {
                DateTime date = startDate.AddDays(i);

                var day = dailyData.FirstOrDefault(
                    x => x.Date == date);

                model.DailyLabels.Add(date.ToString("dd MMM"));

                model.DailyFraudCounts.Add(day?.Fraud ?? 0);

                model.DailySafeCounts.Add(day?.Safe ?? 0);
            }

            return View(model);
        }
    }
}
