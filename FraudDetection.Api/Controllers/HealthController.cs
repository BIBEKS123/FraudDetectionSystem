
using Microsoft.AspNetCore.Mvc;

namespace FraudDetection.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class HealthController : ControllerBase
    {
        [HttpGet]
        public IActionResult Get()
        {
            return Ok(new
            {
                Message = "Fraud Detection API is Running!",
                Status = "Success",
                Project = "AI FinTech Fraud Detection System"
            });
        }
    }
}
