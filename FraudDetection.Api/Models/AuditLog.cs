
using System;
using System.ComponentModel.DataAnnotations;

namespace FraudDetection.Api.Models
{
    public class AuditLog
    {
        public int Id { get; set; }

        // Related transaction (optional for non-transaction activities)
        public int? TransactionId { get; set; }

        [Required]
        [StringLength(50)]
        public string Action { get; set; } = string.Empty;

        [StringLength(50)]
        public string Module { get; set; } = "System";

        [StringLength(256)]
        public string? EmployeeId { get; set; }

        [StringLength(150)]
        public string PerformedBy { get; set; } = "System";

        [StringLength(50)]
        public string? EmployeeRole { get; set; }

        [StringLength(30)]
        public string? PreviousStatus { get; set; }

        [StringLength(30)]
        public string? NewStatus { get; set; }

        [StringLength(1000)]
        public string? Description { get; set; }

        [StringLength(500)]
        public string? Remarks { get; set; }

        [StringLength(50)]
        public string? IpAddress { get; set; }

        [StringLength(500)]
        public string? UserAgent { get; set; }

        [StringLength(20)]
        public string Status { get; set; } = "Success";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
