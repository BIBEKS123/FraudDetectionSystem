
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FraudDetection.Api.Models
{
    public class Invoice
    {
        public int Id { get; set; }

        [Required]
        public int VendorId { get; set; }

        public Vendor? Vendor { get; set; }

        [Required]
        [MaxLength(100)]
        public string InvoiceNumber { get; set; } = string.Empty;

        [Required]
        public DateTime InvoiceDate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        [MaxLength(500)]
        public string? Description { get; set; }

        public bool IsDuplicate { get; set; } = false;

        public int? DuplicateOfInvoiceId { get; set; }

        [MaxLength(30)]
        public string Status { get; set; } = "Received";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
