
using FraudDetection.Api.Data;
using FraudDetection.Api.Models;
using FraudDetection.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text;

namespace FraudDetection.Api.Controllers
{
    [Route("Transactions")]
    [Authorize]
    public class TransactionManagementController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly FraudDetectionService _fraudDetectionService;
        private readonly PaymentApprovalService _paymentApprovalService;

        public TransactionManagementController(
    ApplicationDbContext context,
    FraudDetectionService fraudDetectionService,
    PaymentApprovalService paymentApprovalService)
        {
            _context = context;
            _fraudDetectionService = fraudDetectionService;
            _paymentApprovalService = paymentApprovalService;
        }

        // All authenticated roles can view transactions
        [Authorize(Roles = "Admin,FinanceManager,Reviewer")]
        [HttpGet("")]
        public async Task<IActionResult> Index(
            string? filter,
            string? search,
            string? transactionType,
            DateTime? fromDate,
            DateTime? toDate)
        {
            var query = ApplyFilters(
      filter, search, transactionType, fromDate, toDate);

            var transactions = await query
                .OrderByDescending(t => t.TransactionDate)
                .ToListAsync();
            ViewBag.CurrentFilter = string.IsNullOrWhiteSpace(filter)
                ? "all" : filter.ToLowerInvariant();

            ViewBag.SearchTerm = search ?? "";
            ViewBag.TransactionType = transactionType ?? "";
            ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd") ?? "";
            ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd") ?? "";

            return View(transactions);
        }

        // Admin and Reviewer can create transactions
        [Authorize(Roles = "Admin,Reviewer")]
        [HttpGet("Create")]
        public IActionResult Create()
        {
            return View(new Transaction
            {
                TransactionDate = DateTime.Now
            });
        }

        
        [Authorize(Roles = "Admin,Reviewer")]
        [HttpPost("Create")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Transaction transaction)
        {
            transaction.TransactionNumber =
                transaction.TransactionNumber?.Trim() ?? "";

            if (string.IsNullOrWhiteSpace(transaction.TransactionNumber))
            {
                ModelState.AddModelError(
                    "TransactionNumber",
                    "Transaction number is required");
            }

            if (transaction.Amount <= 0)
            {
                ModelState.AddModelError(
                    "Amount",
                    "Amount must be greater than zero");
            }

            if (transaction.CustomerId <= 0)
            {
                ModelState.AddModelError(
                    "CustomerId",
                    "Enter a valid customer ID");
            }

            if (string.IsNullOrWhiteSpace(transaction.TransactionType) ||
                string.IsNullOrWhiteSpace(transaction.Location) ||
                string.IsNullOrWhiteSpace(transaction.DeviceType))
            {
                ModelState.AddModelError(
                    "",
                    "Please fill in all transaction details");
            }

            bool exists = await _context.Transactions.AnyAsync(t =>
                t.TransactionNumber == transaction.TransactionNumber);

            if (exists)
            {
                ModelState.AddModelError(
                    "TransactionNumber",
                    "This transaction number already exists");
            }

            if (!ModelState.IsValid)
            {
                return View(transaction);
            }

            // Reset ID
            transaction.Id = 0;

            if (transaction.TransactionDate == default)
            {
                transaction.TransactionDate = DateTime.UtcNow;
            }

            // =========================
            // STEP 1: FRAUD ANALYSIS
            // =========================

            _fraudDetectionService.Analyze(transaction);

            transaction.RiskScore = Math.Clamp(
                transaction.RiskScore, 0, 100);

            // =========================
            // STEP 2: RISK CLASSIFICATION
            // =========================

            if (transaction.IsFraud || transaction.RiskScore >= 60)
            {
                transaction.RiskLevel = "High";
            }
            else if (transaction.RiskScore >= 30)
            {
                transaction.RiskLevel = "Medium";
            }
            else
            {
                transaction.RiskLevel = "Low";
            }

            // =========================
            // STEP 3: APPROVAL DECISION
            // =========================

            _paymentApprovalService.Evaluate(transaction);

            // =========================
            // STEP 4: RESET REVIEW DATA
            // =========================

            transaction.ReviewedAt = null;
            transaction.ReviewedBy = null;
            transaction.ReviewRemarks = null;

            transaction.ApprovedBy = null;
            transaction.ApprovedAt = null;
            transaction.ApprovalRemarks = null;

            transaction.RejectedBy = null;
            transaction.RejectedAt = null;
            transaction.RejectionReason = null;

            // =========================
            // STEP 5: PAYMENT DATA
            // =========================

            transaction.PaymentReference = null;
            transaction.PaymentProcessedAt = null;
            transaction.PaymentProcessingStartedAt = null;
            transaction.PaymentFailureReason = null;
            transaction.PaymentRetryCount = 0;
            transaction.PaymentReceiptNumber = null;

            // =========================
            // STEP 6: AUDIT DATA
            // =========================

            transaction.CreatedBy = User.Identity?.Name ?? "Unknown";
            transaction.CreatedAt = DateTime.UtcNow;

            transaction.LastModifiedBy = null;
            transaction.LastModifiedAt = null;

            // =========================
            // STEP 7: SAVE
            // =========================

            _context.Transactions.Add(transaction);

            await _context.SaveChangesAsync();

            // Audit Log
            _context.AuditLogs.Add(new AuditLog
            {
                TransactionId = transaction.Id,
                Action = "Transaction Created",
                PreviousStatus = "-",
                NewStatus = transaction.ApprovalStatus,
                PerformedBy = User.Identity?.Name ?? "Unknown",
                Remarks = $"New transaction created. Amount: {transaction.Amount:C}. Risk Level: {transaction.RiskLevel}.",
                CreatedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();

            TempData["Success"] =
                $"Transaction created successfully. Risk: {transaction.RiskLevel}. Approval: {transaction.ApprovalStatus}.";

            return RedirectToAction(nameof(Index));
        }
        // All roles can view transaction details
        [Authorize(Roles = "Admin,FinanceManager,Reviewer")]
        [HttpGet("Details/{id:int}")]
        public async Task<IActionResult> Details(int id)
        {
            var transaction = await _context.Transactions
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == id);

            if (transaction == null)
                return NotFound("Transaction not found");

            var auditHistory = await _context.AuditLogs
                .AsNoTracking()
                .Where(a => a.TransactionId == id)
                .OrderByDescending(a => a.CreatedAt)
                .ToListAsync();

            ViewBag.AuditHistory = auditHistory;

            return View(transaction);
        }

        // Admin and Reviewer can edit
        [Authorize(Roles = "Admin,Reviewer")]
        [HttpGet("Edit/{id:int}")]
        public async Task<IActionResult> Edit(int id)
        {
            var transaction = await _context.Transactions
                .FirstOrDefaultAsync(t => t.Id == id);

            if (transaction == null)
                return NotFound("Transaction not found");

            return View(transaction);
        }

        [Authorize(Roles = "Admin,Reviewer")]
        [HttpPost("Edit/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Transaction transaction)
        {
            var existing = await _context.Transactions
                .FirstOrDefaultAsync(t => t.Id == id);

            if (existing == null)
                return NotFound("Transaction not found");

            if (existing.ApprovalStatus == "Approved" ||
                existing.ApprovalStatus == "Rejected" ||
                existing.PaymentStatus == "Paid (Demo)" ||
                existing.PaymentStatus == "Processing (Demo)")
            {
                TempData["Error"] =
                    "Approved, rejected or paid transactions cannot be edited.";

                return RedirectToAction(nameof(Index));
            }

            transaction.TransactionNumber =
                transaction.TransactionNumber?.Trim() ?? "";

            if (string.IsNullOrWhiteSpace(transaction.TransactionNumber))
                ModelState.AddModelError("TransactionNumber",
                    "Transaction number is required");

            if (transaction.Amount <= 0)
                ModelState.AddModelError("Amount",
                    "Amount must be greater than zero");

            if (transaction.CustomerId <= 0)
                ModelState.AddModelError("CustomerId",
                    "Enter a valid customer ID");

            if (string.IsNullOrWhiteSpace(transaction.TransactionType) ||
                string.IsNullOrWhiteSpace(transaction.Location) ||
                string.IsNullOrWhiteSpace(transaction.DeviceType))
            {
                ModelState.AddModelError("",
                    "Please fill in all transaction details");
            }

            bool duplicate = await _context.Transactions.AnyAsync(t =>
                t.TransactionNumber == transaction.TransactionNumber &&
                t.Id != id);

            if (duplicate)
                ModelState.AddModelError("TransactionNumber",
                    "This transaction number already exists");

            if (!ModelState.IsValid)
            {
                transaction.Id = id;
                return View(transaction);
            }

            existing.TransactionNumber = transaction.TransactionNumber;
            existing.CustomerId = transaction.CustomerId;
            existing.Amount = transaction.Amount;
            existing.TransactionType = transaction.TransactionType;
            existing.Location = transaction.Location;
            existing.DeviceType = transaction.DeviceType;
            existing.TransactionDate = transaction.TransactionDate;

            _fraudDetectionService.Analyze(existing);

            if (existing.ApprovalStatus != "Approved" &&
                existing.ApprovalStatus != "Rejected" &&
                existing.PaymentStatus != "Paid (Demo)")
            {
                existing.ApprovalStatus =
                    existing.IsFraud || existing.RiskLevel == "High"
                        ? "On Hold"
                        : "Pending";

                existing.PaymentStatus = "Not Initiated";
            }

            await _context.SaveChangesAsync();

            TempData["Success"] = "Transaction updated successfully!";

            return RedirectToAction(nameof(Index));
        }

        // Only Admin can delete transactions
        [Authorize(Roles = "Admin")]
        [HttpPost("Delete/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var transaction = await _context.Transactions
                .FirstOrDefaultAsync(t => t.Id == id);

            if (transaction == null)
                return NotFound("Transaction not found.");

            if (transaction.ApprovalStatus == "Approved" ||
                transaction.ApprovalStatus == "Rejected" ||
                transaction.PaymentStatus == "Paid (Demo)" ||
                !string.IsNullOrWhiteSpace(transaction.PaymentReference))
            {
                TempData["Error"] =
                    "Reviewed or payment-processed transactions cannot be deleted.";

                return RedirectToAction(nameof(Index));
            }

            _context.Transactions.Remove(transaction);
            await _context.SaveChangesAsync();

            TempData["Success"] =
                $"Transaction {transaction.TransactionNumber} deleted successfully.";

            return RedirectToAction(nameof(Index));
        }

        // Admin and FinanceManager can approve
        [Authorize(Roles = "Admin,FinanceManager")]
        [HttpPost("Approve/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id, string? remarks)
        {
            var transaction = await _context.Transactions.FindAsync(id);

            if (transaction == null)
                return NotFound("Transaction not found.");
            if (transaction.ApprovalStatus != "Pending" &&
                transaction.ApprovalStatus != "Pending Approval")
            {
                TempData["Error"] = "Only Pending transactions can be approved.";
                return RedirectToAction("Index");
            }

            bool isHighRisk =
                transaction.IsFraud ||
                transaction.RiskScore >= 70 ||
                string.Equals(transaction.RiskLevel?.Trim(), "High",
                    StringComparison.OrdinalIgnoreCase);

            if (isHighRisk)
            {
                TempData["Error"] =
                    "High-risk or fraud transactions cannot be approved.";

                return RedirectToAction(nameof(Index));
            }

            if (transaction.Amount <= 0)
            {
                TempData["Error"] = "Invalid transaction amount.";
                return RedirectToAction(nameof(Index));
            }

            if (transaction.Amount > 10000m)
            {
                TempData["Error"] =
                    "Manager approval required for transactions above ₹10,000.";

                return RedirectToAction(nameof(Index));
            }

            if (string.IsNullOrWhiteSpace(remarks))
            {
                TempData["Error"] = "Approval remarks are required.";
                return RedirectToAction(nameof(Index));
            }

            remarks = remarks.Trim();

            if (remarks.Length > 500)
            {
                TempData["Error"] = "Remarks cannot exceed 500 characters.";
                return RedirectToAction(nameof(Index));
            }

            string previousStatus = transaction.ApprovalStatus;

            transaction.ApprovalStatus = "Approved";
            transaction.ReviewedBy = User.Identity?.Name ?? "Unknown";
            transaction.ReviewedAt = DateTime.UtcNow;
            transaction.ReviewRemarks = remarks;
            transaction.PaymentStatus = "Approved - Awaiting Payment";

            _context.AuditLogs.Add(new AuditLog
            {
                TransactionId = transaction.Id,
                Action = "Transaction Approved",
                PreviousStatus = previousStatus,
                NewStatus = transaction.ApprovalStatus,
                PerformedBy = User.Identity?.Name ?? "Unknown",
                Remarks = remarks,
                CreatedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();

            TempData["Success"] = "Transaction approved successfully.";

            return RedirectToAction(nameof(Index));
        }

        // Admin and FinanceManager can reject
        [Authorize(Roles = "Admin,FinanceManager")]
        [HttpPost("Reject/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(int id, string? remarks)
        {
            var transaction = await _context.Transactions.FindAsync(id);

            if (transaction == null)
                return NotFound("Transaction not found.");

            bool canReject =
                transaction.ApprovalStatus == "Pending" ||
                transaction.ApprovalStatus == "On Hold";

            if (!canReject)
            {
                TempData["Error"] =
                    "Only Pending or On Hold transactions can be rejected.";

                return RedirectToAction(nameof(Index));
            }

            if (string.IsNullOrWhiteSpace(remarks))
            {
                TempData["Error"] = "Rejection reason is required.";
                return RedirectToAction(nameof(Index));
            }

            remarks = remarks.Trim();

            if (remarks.Length > 500)
            {
                TempData["Error"] =
                    "Rejection reason cannot exceed 500 characters.";

                return RedirectToAction(nameof(Index));
            }

            string previousStatus = transaction.ApprovalStatus;

            transaction.ApprovalStatus = "Rejected";
            transaction.ReviewedBy = User.Identity?.Name ?? "Unknown";
            transaction.ReviewedAt = DateTime.UtcNow;
            transaction.ReviewRemarks = remarks;
            transaction.PaymentStatus = "Rejected";

            _context.AuditLogs.Add(new AuditLog
            {
                TransactionId = transaction.Id,
                Action = "Transaction Rejected",
                PreviousStatus = previousStatus,
                NewStatus = transaction.ApprovalStatus,
                PerformedBy = User.Identity?.Name ?? "Unknown",
                Remarks = remarks,
                CreatedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();

            TempData["Success"] = "Transaction rejected successfully.";

            return RedirectToAction(nameof(Index));
        }

        // Admin and FinanceManager can process demo payment
        [Authorize(Roles = "Admin,FinanceManager")]
        [HttpPost("ProcessPayment/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ProcessPayment(int id)
        {
            var transaction = await _context.Transactions
                .FirstOrDefaultAsync(t => t.Id == id);

            if (transaction == null)
                return NotFound("Transaction not found.");

            if (transaction.ApprovalStatus != "Approved")
            {
                TempData["Error"] =
                    "Payment blocked. Only approved transactions can be paid.";

                return RedirectToAction(nameof(Index));
            }

            if (transaction.IsFraud ||
                transaction.RiskScore >= 70 ||
                transaction.RiskLevel == "High")
            {
                TempData["Error"] =
                    "Payment blocked due to high fraud risk.";

                return RedirectToAction(nameof(Index));
            }

            if (transaction.PaymentStatus == "Paid (Demo)" ||
                !string.IsNullOrWhiteSpace(transaction.PaymentReference))
            {
                TempData["Error"] =
                    "Payment has already been processed.";

                return RedirectToAction(nameof(Index));
            }

            if (transaction.PaymentStatus != "Approved - Awaiting Payment")
            {
                TempData["Error"] =
                    "Transaction is not ready for payment.";

                return RedirectToAction(nameof(Index));
            }

            transaction.PaymentStatus = "Processing (Demo)";

            transaction.PaymentReference =
                "DEMO-" + Guid.NewGuid().ToString("N")[..12]
                    .ToUpperInvariant();

            transaction.PaymentProcessedAt = DateTime.UtcNow;
            transaction.PaymentStatus = "Paid (Demo)";

            _context.AuditLogs.Add(new AuditLog
            {
                TransactionId = transaction.Id,
                Action = "Demo Payment Processed",
                PreviousStatus = "Approved - Awaiting Payment",
                NewStatus = transaction.PaymentStatus,
                PerformedBy = User.Identity?.Name ?? "Unknown",
                Remarks = "Demo payment simulation. No real money transferred.",
                CreatedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();

            TempData["Success"] =
                "Demo payment completed. No real money was transferred.";

            return RedirectToAction(nameof(Index));
        }

        // Admin and FinanceManager can bulk approve
        [Authorize(Roles = "Admin,FinanceManager")]
        [HttpPost("BulkApprove")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkApprove(
            int[] selectedIds,
            string? remarks)
        {
            if (selectedIds == null || selectedIds.Length == 0)
            {
                TempData["Error"] =
                    "Please select at least one transaction.";

                return RedirectToAction(nameof(Index));
            }

            if (string.IsNullOrWhiteSpace(remarks))
            {
                TempData["Error"] = "Approval remarks are required.";
                return RedirectToAction(nameof(Index));
            }

            remarks = remarks.Trim();

            if (remarks.Length > 500)
            {
                TempData["Error"] = "Remarks cannot exceed 500 characters.";
                return RedirectToAction(nameof(Index));
            }

            var ids = selectedIds
                .Where(id => id > 0)
                .Distinct()
                .ToArray();

            if (ids.Length == 0)
            {
                TempData["Error"] = "No valid transactions selected.";
                return RedirectToAction(nameof(Index));
            }

            var transactions = await _context.Transactions
                .Where(t => ids.Contains(t.Id))
                .ToListAsync();

            int approvedCount = 0;
            int skippedCount = ids.Length - transactions.Count;

            foreach (var transaction in transactions)
            {
                bool isHighRisk =
                    transaction.IsFraud ||
                    transaction.RiskScore >= 70 ||
                    string.Equals(transaction.RiskLevel?.Trim(), "High",
                        StringComparison.OrdinalIgnoreCase);

                bool canApprove =
                    transaction.ApprovalStatus == "Pending" &&
                    !isHighRisk &&
                    transaction.Amount > 0 &&
                    transaction.Amount <= 10000m;

                if (!canApprove)
                {
                    skippedCount++;
                    continue;
                }

                string previousStatus = transaction.ApprovalStatus;

                transaction.ApprovalStatus = "Approved";
                transaction.ReviewedBy = User.Identity?.Name ?? "Unknown";
                transaction.ReviewedAt = DateTime.UtcNow;
                transaction.ReviewRemarks = remarks;
                transaction.PaymentStatus = "Approved - Awaiting Payment";

                _context.AuditLogs.Add(new AuditLog
                {
                    TransactionId = transaction.Id,
                    Action = "Bulk Transaction Approved",
                    PreviousStatus = previousStatus,
                    NewStatus = transaction.ApprovalStatus,
                    PerformedBy = User.Identity?.Name ?? "Unknown",
                    Remarks = remarks,
                    CreatedAt = DateTime.UtcNow
                });

                approvedCount++;
            }

            await _context.SaveChangesAsync();

            TempData["Success"] =
                $"{approvedCount} transaction(s) approved. {skippedCount} skipped.";

            return RedirectToAction(nameof(Index));
        }

        // Admin and FinanceManager can bulk reject
        [Authorize(Roles = "Admin,FinanceManager")]
        [HttpPost("BulkReject")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkReject(
            int[] selectedIds,
            string? remarks)
        {
            if (selectedIds == null || selectedIds.Length == 0)
            {
                TempData["Error"] =
                    "Please select at least one transaction.";

                return RedirectToAction(nameof(Index));
            }

            if (string.IsNullOrWhiteSpace(remarks))
            {
                TempData["Error"] = "Rejection reason is required.";
                return RedirectToAction(nameof(Index));
            }

            remarks = remarks.Trim();

            if (remarks.Length > 500)
            {
                TempData["Error"] =
                    "Rejection reason cannot exceed 500 characters.";

                return RedirectToAction(nameof(Index));
            }

            var ids = selectedIds
                .Where(id => id > 0)
                .Distinct()
                .ToArray();

            if (ids.Length == 0)
            {
                TempData["Error"] = "No valid transactions selected.";
                return RedirectToAction(nameof(Index));
            }

            var transactions = await _context.Transactions
                .Where(t => ids.Contains(t.Id))
                .ToListAsync();

            int rejectedCount = 0;
            int skippedCount = ids.Length - transactions.Count;

            foreach (var transaction in transactions)
            {
                bool canReject =
                    transaction.ApprovalStatus == "Pending" ||
                    transaction.ApprovalStatus == "On Hold";

                if (!canReject)
                {
                    skippedCount++;
                    continue;
                }

                string previousStatus = transaction.ApprovalStatus;

                transaction.ApprovalStatus = "Rejected";
                transaction.ReviewedBy = User.Identity?.Name ?? "Unknown";
                transaction.ReviewedAt = DateTime.UtcNow;
                transaction.ReviewRemarks = remarks;
                transaction.PaymentStatus = "Rejected";

                _context.AuditLogs.Add(new AuditLog
                {
                    TransactionId = transaction.Id,
                    Action = "Bulk Transaction Rejected",
                    PreviousStatus = previousStatus,
                    NewStatus = transaction.ApprovalStatus,
                    PerformedBy = User.Identity?.Name ?? "Unknown",
                    Remarks = remarks,
                    CreatedAt = DateTime.UtcNow
                });

                rejectedCount++;
            }

            await _context.SaveChangesAsync();

            TempData["Success"] =
                $"{rejectedCount} transaction(s) rejected. {skippedCount} skipped.";

            return RedirectToAction(nameof(Index));
        }

        // All three roles can export CSV
        [Authorize(Roles = "Admin,FinanceManager,Reviewer")]
        [HttpGet("ExportCsv")]
        public async Task<IActionResult> ExportCsv(
            string? filter,
            string? search,
            string? transactionType,
            DateTime? fromDate,
            DateTime? toDate)
        {
            var transactions = await ApplyFilters(
                filter, search, transactionType, fromDate, toDate)
                .OrderByDescending(t => t.TransactionDate)
                .ToListAsync();

            var csv = new StringBuilder();

            csv.AppendLine(
                "Id,Transaction Number,Customer ID,Amount,Transaction Type,Location,Device Type,Transaction Date,Is Fraud,Risk Score,Risk Level,Fraud Reason,Approval Status,Payment Status,Reviewed By,Reviewed At,Review Remarks,Payment Reference,Payment Processed At");

            foreach (var t in transactions)
            {
                csv.AppendLine(string.Join(",", new[]
                {
                    t.Id.ToString(CultureInfo.InvariantCulture),
                    EscapeCsv(t.TransactionNumber),
                    t.CustomerId.ToString(CultureInfo.InvariantCulture),
                    t.Amount.ToString(CultureInfo.InvariantCulture),
                    EscapeCsv(t.TransactionType),
                    EscapeCsv(t.Location),
                    EscapeCsv(t.DeviceType),
                    EscapeCsv(t.TransactionDate.ToString(
                        "yyyy-MM-dd HH:mm:ss",
                        CultureInfo.InvariantCulture)),
                    t.IsFraud.ToString(),
                    t.RiskScore.ToString(CultureInfo.InvariantCulture),
                    EscapeCsv(t.RiskLevel),
                    EscapeCsv(t.FraudReason),
                    EscapeCsv(t.ApprovalStatus),
                    EscapeCsv(t.PaymentStatus),
                    EscapeCsv(t.ReviewedBy),
                    EscapeCsv(t.ReviewedAt?.ToString(
                        "yyyy-MM-dd HH:mm:ss",
                        CultureInfo.InvariantCulture)),
                    EscapeCsv(t.ReviewRemarks),
                    EscapeCsv(t.PaymentReference),
                    EscapeCsv(t.PaymentProcessedAt?.ToString(
                        "yyyy-MM-dd HH:mm:ss",
                        CultureInfo.InvariantCulture))
                }));
            }

            byte[] fileBytes =
                new UTF8Encoding(true).GetBytes(csv.ToString());

            return File(
                fileBytes,
                "text/csv; charset=utf-8",
                $"FraudGuard_Transactions_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
        }

        private IQueryable<Transaction> ApplyFilters(
            string? filter,
            string? search,
            string? transactionType,
            DateTime? fromDate,
            DateTime? toDate)
        {
            var query = _context.Transactions.AsNoTracking();

            if (string.Equals(filter, "fraud",
                StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(t => t.IsFraud);
            }
            else if (string.Equals(filter, "safe",
                StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(t => !t.IsFraud);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();

                if (int.TryParse(search, out int customerId))
                {
                    query = query.Where(t =>
                        t.TransactionNumber.Contains(search) ||
                        t.TransactionType.Contains(search) ||
                        t.Location.Contains(search) ||
                        t.DeviceType.Contains(search) ||
                        t.CustomerId == customerId);
                }
                else
                {
                    query = query.Where(t =>
                        t.TransactionNumber.Contains(search) ||
                        t.TransactionType.Contains(search) ||
                        t.Location.Contains(search) ||
                        t.DeviceType.Contains(search));
                }
            }

            if (!string.IsNullOrWhiteSpace(transactionType))
            {
                string type = transactionType.Trim();
                query = query.Where(t =>
                    t.TransactionType.Contains(type));
            }

            if (fromDate.HasValue)
            {
                query = query.Where(t =>
                    t.TransactionDate >= fromDate.Value.Date);
            }

            if (toDate.HasValue)
            {
                DateTime endDate = toDate.Value.Date.AddDays(1);

                query = query.Where(t =>
                    t.TransactionDate < endDate);
            }

            return query;
        }

        private static string EscapeCsv(string? value)
        {
            value ??= string.Empty;

            if (value.Length > 0 &&
                "=+-@\t\r".Contains(value[0]))
            {
                value = "'" + value;
            }

            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }
}
