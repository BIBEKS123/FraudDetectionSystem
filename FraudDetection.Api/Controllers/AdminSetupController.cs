
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace FraudDetection.Api.Controllers
{
    public class AdminSetupController : Controller
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly IConfiguration _configuration;

        public AdminSetupController(
            UserManager<IdentityUser> userManager,
            RoleManager<IdentityRole> roleManager,
            IConfiguration configuration)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _configuration = configuration;
        }

        [HttpGet]
        public IActionResult Index()
        {
            return View("~/Views/AdminSetup/Index.cshtml");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateAdmin(
            string email,
            string password,
            string setupKey)
        {
            var configuredKey = _configuration["AdminSetup:Key"];

            if (string.IsNullOrWhiteSpace(configuredKey) ||
                string.IsNullOrWhiteSpace(setupKey) ||
                !string.Equals(configuredKey, setupKey, StringComparison.Ordinal))
            {
                return Unauthorized("Invalid setup key.");
            }

            var admins = await _userManager.GetUsersInRoleAsync("Admin");

            if (admins.Count > 0)
                return BadRequest("An Admin account already exists.");

            if (string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password))
            {
                return BadRequest("Email and password are required.");
            }

            if (!await _roleManager.RoleExistsAsync("Admin"))
                return BadRequest("Admin role does not exist.");

            var normalizedEmail = email.Trim();

            var user = new IdentityUser
            {
                UserName = normalizedEmail,
                Email = normalizedEmail,
                EmailConfirmed = true
            };

            var result = await _userManager.CreateAsync(user, password);

            if (!result.Succeeded)
                return BadRequest(result.Errors.Select(e => e.Description));

            var roleResult = await _userManager.AddToRoleAsync(user, "Admin");

            if (!roleResult.Succeeded)
            {
                await _userManager.DeleteAsync(user);
                return BadRequest(roleResult.Errors.Select(e => e.Description));
            }

            return Ok("First Admin account created successfully.");
        }
    }
}
