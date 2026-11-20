using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FraudDetection.Api.Controllers
{
    [Authorize]
    public class HeartbeatController : Controller
    {
        [HttpGet]
        public IActionResult Ping()
        {
            return Ok(new
            {
                status = "Active",
                timestamp = DateTime.UtcNow
            });
        }
    }
}