
using FraudDetection.Api.Data;
using Microsoft.AspNetCore.Identity;
using System.Security.Claims;

namespace FraudDetection.Api.Middleware
{
    public class EmployeeActivityMiddleware
    {
        private readonly RequestDelegate _next;

        public EmployeeActivityMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context, ApplicationDbContext db)
        {
            if (context.User.Identity?.IsAuthenticated == true)
            {
                var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);

                if (!string.IsNullOrEmpty(userId))
                {
                    var user = await db.Users.FindAsync(userId);

                    if (user != null)
                    {
                        user.LastActivityAt = DateTime.UtcNow;
                        user.IsOnline = true;

                        await db.SaveChangesAsync();
                    }
                }
            }

            await _next(context);
        }
    }
}
