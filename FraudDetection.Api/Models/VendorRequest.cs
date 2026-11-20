
using System.ComponentModel.DataAnnotations;

namespace FraudDetection.Api.Models
{
    public class VendorRequest
    {
        [Required]
        [MaxLength(20)]
        public string VendorCode { get; set; } = string.Empty;

        [Required]
        [MaxLength(150)]
        public string VendorName { get; set; } = string.Empty;

        [RegularExpression(
            @"^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$",
            ErrorMessage = "Invalid GSTIN format.")]
        public string? GSTIN { get; set; }

        [EmailAddress]
        public string? Email { get; set; }

        public string? Phone { get; set; }

        public string? BankAccountHolderName { get; set; }

        [RegularExpression(@"^[0-9]{4}$",
            ErrorMessage = "Enter the last 4 account digits.")]
        public string? BankAccountLast4 { get; set; }

        [RegularExpression(@"^[A-Z]{4}0[A-Z0-9]{6}$",
            ErrorMessage = "Invalid IFSC format.")]
        public string? IFSCCode { get; set; }
    }
}
