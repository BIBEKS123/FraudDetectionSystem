
using FraudDetection.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FraudDetection.Api.Controllers
{
    [Route("AuditLog")]
    [Authorize(Roles = "Admin")]
    public class AuditLogController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AuditLogController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index(
            string? search,
            string? action)
        {
            var baseQuery = _context.AuditLogs.AsNoTracking();

            // Dashboard statistics: all audit records
            var today = DateTime.UtcNow.Date;
            var tomorrow = today.AddDays(1);

            ViewBag.TotalLogs = await baseQuery.CountAsync();

            ViewBag.TodayLogs = await baseQuery.CountAsync(x =>
                x.CreatedAt >= today && x.CreatedAt < tomorrow);

            ViewBag.SuccessLogs = await baseQuery.CountAsync(x =>
                x.Status == "Success");

            ViewBag.FailedLogs = await baseQuery.CountAsync(x =>
                x.Status == "Failed");

            // Search and filters
            var query = baseQuery;

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();

                bool isTransactionId = int.TryParse(search, out int transactionId);

                query = query.Where(x =>
                    (x.PerformedBy != null && x.PerformedBy.Contains(search)) ||
                    (x.EmployeeId != null && x.EmployeeId.Contains(search)) ||
                    (x.EmployeeRole != null && x.EmployeeRole.Contains(search)) ||
                    (x.Module != null && x.Module.Contains(search)) ||
                    (x.Action != null && x.Action.Contains(search)) ||
                    (x.Description != null && x.Description.Contains(search)) ||
                    (x.Remarks != null && x.Remarks.Contains(search)) ||
                    (x.IpAddress != null && x.IpAddress.Contains(search)) ||
                    (x.UserAgent != null && x.UserAgent.Contains(search)) ||
                    (x.Status != null && x.Status.Contains(search)) ||
                    (isTransactionId && x.TransactionId == transactionId)
                );
            }

            if (!string.IsNullOrWhiteSpace(action))
            {
                action = action.Trim();
                query = query.Where(x => x.Action == action);
            }

            var logs = await query
                .OrderByDescending(x => x.CreatedAt)
                .ThenByDescending(x => x.Id)
                .ToListAsync();

            // Preserve search values in the view
            ViewBag.Search = search ?? "";
            ViewBag.SelectedAction = action ?? "";

            // Action dropdown
            ViewBag.Actions = await baseQuery
                .Where(x => x.Action != null && x.Action != "")
                .Select(x => x.Action)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync();

            return View(logs);
        }
    }
}
