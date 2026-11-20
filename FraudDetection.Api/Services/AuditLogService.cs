
using FraudDetection.Api.Data;
using FraudDetection.Api.Models;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;

namespace FraudDetection.Api.Services
{
    public class AuditLogService
    {
        private readonly ApplicationDbContext _context;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public AuditLogService(
            ApplicationDbContext context,
            IHttpContextAccessor httpContextAccessor)
        {
            _context = context;
            _httpContextAccessor = httpContextAccessor;
        }

        public async Task LogAsync(
            string action,
            string module,
            string description,
            int? transactionId = null,
            string? previousStatus = null,
            string? newStatus = null,
            string? remarks = null,
            string status = "Success")
        {
            var httpContext = _httpContextAccessor.HttpContext;
            var user = httpContext?.User;

            var log = new AuditLog
            {
                TransactionId = transactionId,
                Action = action,
                Module = module,
                Description = description,

                EmployeeId = user?.FindFirstValue(
                    ClaimTypes.NameIdentifier),

                PerformedBy = user?.FindFirstValue(
                    ClaimTypes.Email)
                    ?? user?.Identity?.Name
                    ?? "System",

                EmployeeRole = user?.FindFirstValue(
                    ClaimTypes.Role),

                PreviousStatus = previousStatus,
                NewStatus = newStatus,
                Remarks = remarks,

                IpAddress = httpContext?.Connection
                    .RemoteIpAddress?.ToString(),

                UserAgent = httpContext?.Request
                    .Headers.UserAgent.ToString(),

                Status = status,
                CreatedAt = DateTime.UtcNow
            };

            _context.AuditLogs.Add(log);
            await _context.SaveChangesAsync();
        }
    }
}
