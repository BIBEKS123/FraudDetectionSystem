
using Microsoft.AspNetCore.Mvc;

namespace FraudDetection.Api.Controllers
{
    public class PredictionController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
