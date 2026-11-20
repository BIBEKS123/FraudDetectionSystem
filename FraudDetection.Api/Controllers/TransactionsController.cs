
using FraudDetection.Api.Data;
using FraudDetection.Api.Models;
using FraudDetection.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FraudDetection.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class TransactionsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly FraudDetectionService _fraudDetectionService;
        private readonly AuditLogService _auditLogService;


        public TransactionsController(
            ApplicationDbContext context,
            FraudDetectionService fraudDetectionService,
            AuditLogService auditLogService)
        {
            _context = context;
            _fraudDetectionService = fraudDetectionService;
            _auditLogService = auditLogService;
        }


        // GET: api/transactions
        [HttpGet]
        public async Task<IActionResult> GetAllTransactions()
        {
            var transactions = await _context.Transactions
                .AsNoTracking()
                .ToListAsync();

            return Ok(transactions);
        }

        // GET: api/transactions/1
        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetTransactionById(int id)
        {
            var transaction = await _context.Transactions
                .FindAsync(id);

            if (transaction == null)
            {
                return NotFound("Transaction not found");
            }

            return Ok(transaction);
        }

        // GET: api/transactions/fraud
        [HttpGet("fraud")]
        public async Task<IActionResult> GetFraudTransactions()
        {
            var fraudTransactions = await _context.Transactions
                .AsNoTracking()
                .Where(t => t.IsFraud)
                .ToListAsync();

            return Ok(fraudTransactions);
        }


        // GET: api/transactions/dashboard
        [HttpGet("dashboard")]
        public async Task<IActionResult> GetDashboard()
        {
            int totalTransactions = await _context.Transactions.CountAsync();

            int fraudCount = await _context.Transactions
                .CountAsync(t => t.IsFraud);

            int safeCount = totalTransactions - fraudCount;

            decimal totalAmount = await _context.Transactions
                .SumAsync(t => (decimal?)t.Amount) ?? 0;

            int highRiskCount = await _context.Transactions
                .CountAsync(t => t.RiskScore >= 60);

            double fraudPercentage = totalTransactions > 0
                ? Math.Round((double)fraudCount / totalTransactions * 100, 2)
                : 0;

            return Ok(new
            {
                TotalTransactions = totalTransactions,
                FraudTransactions = fraudCount,
                SafeTransactions = safeCount,
                HighRiskTransactions = highRiskCount,
                TotalTransactionAmount = totalAmount,
                FraudPercentage = fraudPercentage
            });
        }

        // POST: api/transactions
        [HttpPost]
        public async Task<IActionResult> AddTransaction(
            Transaction transaction)
        {
            if (transaction.Amount <= 0)
            {
                return BadRequest(
                    "Amount must be greater than zero");
            }

            if (string.IsNullOrWhiteSpace(
                transaction.TransactionNumber))
            {
                return BadRequest(
                    "Transaction number is required");
            }

            bool exists = await _context.Transactions
                .AnyAsync(t => t.TransactionNumber ==
                    transaction.TransactionNumber);

            if (exists)
            {
                return BadRequest(
                    "Transaction number already exists");
            }

            transaction.Id = 0;

            if (transaction.TransactionDate == default)
            {
                transaction.TransactionDate = DateTime.UtcNow;
            }

            // Automatically analyze transaction
            _fraudDetectionService.Analyze(transaction);

            // Save transaction in SQL Server
            _context.Transactions.Add(transaction);

            await _context.SaveChangesAsync();
            await _auditLogService.LogAsync(
    action: "Transaction Created",
    module: "Transactions",
    description: $"New transaction {transaction.TransactionNumber} created. Amount: {transaction.Amount}",
    transactionId: transaction.Id,
    newStatus: "Created",
    remarks: "Transaction added and fraud analysis completed."
);

            return CreatedAtAction(
                nameof(GetTransactionById),
                new { id = transaction.Id },
                transaction
            );
        }
    }
}
