
using System.ComponentModel.DataAnnotations;

namespace FraudDetection.Api.Models
{
    public class VendorBankChangeRequest
    {
        public int Id { get; set; }

        [Required]
        public int VendorId { get; set; }

        public Vendor? Vendor { get; set; }

        [Required]
        [MaxLength(150)]
        public string OldAccountHolderName { get; set; } = string.Empty;

        [Required]
        [RegularExpression(@"^[0-9]{4}$",
            ErrorMessage = "Enter exactly 4 digits.")]
        public string OldAccountLast4 { get; set; } = string.Empty;

        [Required]
        [RegularExpression(@"^[0-9]{4}$",
            ErrorMessage = "Enter exactly 4 digits.")]
        public string NewAccountLast4 { get; set; } = string.Empty;

        [Required]
        [MaxLength(150)]
        public string NewAccountHolderName { get; set; } = string.Empty;

        [Required]
        [RegularExpression(@"^[A-Z]{4}0[A-Z0-9]{6}$",
            ErrorMessage = "Invalid IFSC code.")]
        public string NewIFSCCode { get; set; } = string.Empty;

        [Required]
        [MaxLength(500)]
        public string ChangeReason { get; set; } = string.Empty;

        [MaxLength(30)]
        public string Status { get; set; } = "Pending";

        public DateTime RequestedAt { get; set; } = DateTime.UtcNow;

        public DateTime? ReviewedAt { get; set; }

        [MaxLength(150)]
        public string? ReviewedBy { get; set; }

        [MaxLength(500)]
        public string? ReviewRemarks { get; set; }
    }
}
