
using FraudDetection.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FraudDetection.Api.Controllers
{
    public class PredictionHistoryController : Controller
    {
        private readonly ApplicationDbContext _context;

        public PredictionHistoryController(
            ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var history = await _context.Transactions
                .OrderByDescending(t => t.TransactionDate)
                .Take(100)
                .ToListAsync();

            return View(history);
        }
    }
}
