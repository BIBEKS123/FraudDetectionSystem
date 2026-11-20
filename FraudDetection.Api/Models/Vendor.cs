
using System.ComponentModel.DataAnnotations;

namespace FraudDetection.Api.Models
{
    public class Vendor
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(20)]
        public string VendorCode { get; set; } = string.Empty;

        [Required]
        [MaxLength(150)]
        public string VendorName { get; set; } = string.Empty;

        [MaxLength(15)]
        public string? GSTIN { get; set; }

        [EmailAddress]
        [MaxLength(150)]
        public string? Email { get; set; }

        [MaxLength(20)]
        public string? Phone { get; set; }

        [MaxLength(150)]
        public string? BankAccountHolderName { get; set; }

        [RegularExpression(@"^[0-9]{4}$",
            ErrorMessage = "Enter only the last 4 account digits.")]
        public string? BankAccountLast4 { get; set; }

        [RegularExpression(@"^[A-Z]{4}0[A-Z0-9]{6}$",
            ErrorMessage = "Invalid IFSC format.")]
        public string? IFSCCode { get; set; }

        public bool BankDetailsVerified { get; set; } = false;

        public DateTime? BankDetailsUpdatedAt { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public bool IsActive { get; set; } = true;
    }
}

