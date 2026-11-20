
using System.ComponentModel.DataAnnotations;

namespace FraudDetection.Api.Models
{
    public class PasswordResetOtp
    {
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; } = "";

        [Required]
        public string OtpHash { get; set; } = "";

        [Required]
        public string Salt { get; set; } = "";

        public DateTime CreatedAtUtc { get; set; }

        public DateTime ExpiresAtUtc { get; set; }

        public int FailedAttempts { get; set; }

        public bool IsVerified { get; set; }

        public bool IsUsed { get; set; }
    }
}
