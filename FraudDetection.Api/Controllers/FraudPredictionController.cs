
using FraudDetection.Api.MLModels;
using FraudDetection.Api.Services;
using FraudDetection.Api.Models;
using FraudDetection.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FraudDetection.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class FraudPredictionController : ControllerBase
    {
        private readonly FraudMLService _fraudMLService;
        private readonly FraudDetectionService _fraudDetectionService;
        private readonly ApplicationDbContext _context;

        public FraudPredictionController(
            FraudMLService fraudMLService,
            FraudDetectionService fraudDetectionService,
            ApplicationDbContext context)
        {
            _fraudMLService = fraudMLService;
            _fraudDetectionService = fraudDetectionService;
            _context = context;
        }

        [HttpPost("predict")]
        public async Task<IActionResult> Predict(
            [FromBody] FraudPredictionRequest request)
        {
            if (request == null ||
                request.Amount <= 0 ||
                float.IsNaN(request.Amount) ||
                float.IsInfinity(request.Amount))
            {
                return BadRequest("Enter a valid transaction amount.");
            }

            if (string.IsNullOrWhiteSpace(request.TransactionType) ||
                string.IsNullOrWhiteSpace(request.Location) ||
                string.IsNullOrWhiteSpace(request.DeviceType))
            {
                return BadRequest("All transaction details are required.");
            }

            var input = new FraudPredictionInput
            {
                Amount = request.Amount,
                TransactionType = request.TransactionType.Trim(),
                Location = request.Location.Trim(),
                DeviceType = request.DeviceType.Trim()
            };

            // ML prediction
            var prediction = _fraudMLService.Predict(input);

            if (float.IsNaN(prediction.Probability) ||
                float.IsInfinity(prediction.Probability))
            {
                return StatusCode(500, "ML model returned an invalid prediction.");
            }

            // Create transaction
            var transaction = new Transaction
            {
                TransactionNumber =
                    "TXN-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),

                CustomerId = 1,
                Amount = (decimal)request.Amount,
                TransactionType = input.TransactionType,
                Location = input.Location,
                DeviceType = input.DeviceType,
                TransactionDate = DateTime.Now
            };

            // Combined ML + rule-based risk analysis
            _fraudDetectionService.Analyze(
                transaction,
                prediction.Probability,
                prediction.PredictedIsFraud
            );

            // Approval workflow
            transaction.ApprovalStatus =
                transaction.IsFraud || transaction.RiskLevel == "High"
                    ? "On Hold"
                    : "Pending";

            // Payment workflow
            transaction.PaymentStatus = "Not Initiated";

            transaction.ReviewedAt = null;
            transaction.ReviewedBy = null;
            transaction.ReviewRemarks = null;
            transaction.PaymentReference = null;
            transaction.PaymentProcessedAt = null;

            _context.Transactions.Add(transaction);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                Success = true,
                TransactionId = transaction.Id,
                TransactionNumber = transaction.TransactionNumber,

                PredictedIsFraud = transaction.IsFraud,
                Prediction = transaction.IsFraud ? "Fraud" : "Safe",

                MLProbability = Math.Round(
                    prediction.Probability * 100, 2),

                RiskScore = transaction.RiskScore,
                RiskLevel = transaction.RiskLevel,
                FraudReason = transaction.FraudReason,

                ApprovalStatus = transaction.ApprovalStatus,
                PaymentStatus = transaction.PaymentStatus,

                Message = transaction.IsFraud
                    ? "Suspicious transaction detected. Payment placed on hold."
                    : "Prediction completed. Transaction is awaiting approval."
            });
        }

        [HttpGet("history")]
        public async Task<IActionResult> GetPredictionHistory()
        {
            var history = await _context.Transactions
                .AsNoTracking()
                .OrderByDescending(t => t.TransactionDate)
                .Take(50)
                .Select(t => new
                {
                    t.Id,
                    t.TransactionNumber,
                    t.Amount,
                    t.TransactionType,
                    t.Location,
                    t.DeviceType,
                    t.IsFraud,
                    t.RiskScore,
                    t.RiskLevel,
                    t.FraudReason,
                    t.ApprovalStatus,
                    t.PaymentStatus,
                    t.PaymentReference,
                    t.TransactionDate
                })
                .ToListAsync();

            return Ok(history);
        }
    }
}
