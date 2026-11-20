using Microsoft.AspNetCore.Identity;

namespace FraudDetection.Api.Models
{
    public class ApplicationUser : IdentityUser
    {
        public DateTime? LastLoginAt { get; set; }

        public DateTime? LastActivityAt { get; set; }

        public bool IsOnline { get; set; }
    }
}