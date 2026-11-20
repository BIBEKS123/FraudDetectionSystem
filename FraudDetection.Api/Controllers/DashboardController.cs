
using FraudDetection.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FraudDetection.Api.Controllers
{
    [Authorize(Roles = "Admin,FinanceManager,Reviewer")]
    public class DashboardController : Controller
    {
        private readonly ApplicationDbContext _context;

        public DashboardController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            ViewBag.TotalTransactions =
                await _context.Transactions.CountAsync();

            ViewBag.FraudTransactions =
                await _context.Transactions.CountAsync(t => t.IsFraud);

            ViewBag.SafeTransactions =
                ViewBag.TotalTransactions - ViewBag.FraudTransactions;

            ViewBag.HighRiskTransactions =
                await _context.Transactions.CountAsync(
                    t => t.RiskScore >= 70);

            ViewBag.TotalAmount =
                await _context.Transactions
                    .SumAsync(t => (decimal?)t.Amount) ?? 0;

            ViewBag.FraudPercentage =
                ViewBag.TotalTransactions > 0
                ? Math.Round(
                    (double)ViewBag.FraudTransactions /
                    ViewBag.TotalTransactions * 100, 2)
                : 0;

            ViewBag.UserRole =
                User.IsInRole("Admin") ? "Admin" :
                User.IsInRole("FinanceManager") ? "Finance Manager" :
                "Reviewer";

            return View();
        }
    }
}
