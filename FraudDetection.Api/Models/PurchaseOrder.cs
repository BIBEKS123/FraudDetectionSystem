
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FraudDetection.Api.Models
{
    public class PurchaseOrder
    {
        public int Id { get; set; }

        [Required]
        public int VendorId { get; set; }

        public Vendor? Vendor { get; set; }

        [Required]
        [MaxLength(100)]
        public string PONumber { get; set; } = string.Empty;

        [Required]
        public DateTime PODate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalAmount { get; set; }

        [MaxLength(500)]
        public string? Description { get; set; }

        [MaxLength(30)]
        public string Status { get; set; } = "Open";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
