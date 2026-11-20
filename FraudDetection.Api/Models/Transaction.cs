using System;
using System.ComponentModel.DataAnnotations;

namespace FraudDetection.Api.Models
{
    public class Transaction
    {
        public int Id { get; set; }

        [Required]
        public string TransactionNumber { get; set; } = string.Empty;

        public int CustomerId { get; set; }

        [Range(0.01, double.MaxValue)]
        public decimal Amount { get; set; }

        public string TransactionType { get; set; } = string.Empty;

        public string Location { get; set; } = string.Empty;

        public string DeviceType { get; set; } = string.Empty;

        public DateTime TransactionDate { get; set; } = DateTime.UtcNow;

        // =========================
        // FRAUD DETECTION
        // =========================

        public bool IsFraud { get; set; }

        [Range(0, 100)]
        public int RiskScore { get; set; }

        public string FraudReason { get; set; } = string.Empty;

        [StringLength(20)]
        public string RiskLevel { get; set; } = "Low";

        // =========================
        // APPROVAL WORKFLOW
        // =========================

        [StringLength(30)]
        public string ApprovalStatus { get; set; } = "Pending Approval";

        // 0 = No approval
        // 1 = Reviewer
        // 2 = Finance Manager
        // 3 = Admin

        public int ApprovalLevel { get; set; } = 0;

        [StringLength(50)]
        public string RequiredApprovalRole { get; set; } = "Reviewer";

        // Review details

        public DateTime? ReviewedAt { get; set; }

        [StringLength(100)]
        public string? ReviewedBy { get; set; }

        [StringLength(500)]
        public string? ReviewRemarks { get; set; }

        // Approval details

        [StringLength(100)]
        public string? ApprovedBy { get; set; }

        public DateTime? ApprovedAt { get; set; }

        [StringLength(500)]
        public string? ApprovalRemarks { get; set; }

        // Rejection details

        [StringLength(100)]
        public string? RejectedBy { get; set; }

        public DateTime? RejectedAt { get; set; }

        [StringLength(500)]
        public string? RejectionReason { get; set; }

        // =========================
        // PAYMENT HOLD
        // =========================

        public bool IsOnHold { get; set; } = false;

        [StringLength(500)]
        public string? HoldReason { get; set; }

        public DateTime? HoldCreatedAt { get; set; }

        [StringLength(100)]
        public string? HoldReleasedBy { get; set; }

        public DateTime? HoldReleasedAt { get; set; }

        // =========================
        // PAYMENT PROCESSING
        // =========================

        [StringLength(30)]
        public string PaymentStatus { get; set; } = "Not Initiated";

        public DateTime? PaymentProcessingStartedAt { get; set; }

        public DateTime? PaymentProcessedAt { get; set; }

        [StringLength(100)]
        public string? PaymentReference { get; set; }

        [StringLength(500)]
        public string? PaymentFailureReason { get; set; }

        public int PaymentRetryCount { get; set; } = 0;

        // =========================
        // PAYMENT RECEIPT
        // =========================

        [StringLength(100)]
        public string? PaymentReceiptNumber { get; set; }

        // =========================
        // AUDIT
        // =========================

        [StringLength(100)]
        public string? CreatedBy { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [StringLength(100)]
        public string? LastModifiedBy { get; set; }

        public DateTime? LastModifiedAt { get; set; }
    }
}