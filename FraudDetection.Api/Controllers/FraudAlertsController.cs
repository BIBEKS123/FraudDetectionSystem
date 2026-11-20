
using FraudDetection.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FraudDetection.Api.Controllers
{
    [Authorize(Roles = "Admin,FinanceManager,Reviewer")]
    public class FraudAlertsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public FraudAlertsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Fraud Alerts Dashboard
        public async Task<IActionResult> Index()
        {
            var alerts = await _context.Transactions
                .AsNoTracking()
                .Where(t => t.IsFraud || t.RiskScore >= 40)
                .OrderByDescending(t => t.RiskScore)
                .ThenByDescending(t => t.TransactionDate)
                .ToListAsync();

            return View(alerts);
        }

        // View individual transaction details
        public async Task<IActionResult> Details(int id)
        {
            var transaction = await _context.Transactions
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == id);

            if (transaction == null)
            {
                return NotFound();
            }

            return View("~/Views/PredictionHistory/Details.cshtml", transaction);
        }
    }
}
