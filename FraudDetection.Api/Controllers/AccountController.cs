
using FraudDetection.Api.Data;
using FraudDetection.Api.Models;
using FraudDetection.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;

namespace FraudDetection.Api.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ApplicationDbContext _context;
        private readonly EmailService _emailService;
        private readonly AuditLogService _auditLogService;

        public AccountController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            ApplicationDbContext context,
            EmailService emailService,
            AuditLogService auditLogService)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _context = context;
            _emailService = emailService;
            _auditLogService = auditLogService;
        }

        // REGISTER
        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var email = model.Email.Trim();

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                LastLoginAt = DateTime.UtcNow,
                LastActivityAt = DateTime.UtcNow,
                IsOnline = true
            };

            var result = await _userManager.CreateAsync(
                user, model.Password);

            if (result.Succeeded)
            {
                var roleResult = await _userManager.AddToRoleAsync(
                    user, "Reviewer");

                if (!roleResult.Succeeded)
                {
                    await _userManager.DeleteAsync(user);

                    foreach (var error in roleResult.Errors)
                        ModelState.AddModelError("", error.Description);

                    return View(model);
                }

                await _auditLogService.LogAsync(
                    action: "Employee Registered",
                    module: "Account",
                    description: $"New employee account created: {email}",
                    remarks: "Default Reviewer role assigned.",
                    status: "Success"
                );

                await _signInManager.SignInAsync(user, false);

                return RedirectToAction("Index", "Dashboard");
            }

            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);

            return View(model);
        }

        // LOGIN
        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;
            return View(new LoginViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(
            LoginViewModel model,
            string? returnUrl = null)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.ReturnUrl = returnUrl;
                return View(model);
            }

            var email = model.Email.Trim();

            var result = await _signInManager.PasswordSignInAsync(
                email,
                model.Password,
                model.RememberMe,
                lockoutOnFailure: true);

            if (result.Succeeded)
            {
                var loggedInUser = await _userManager.FindByEmailAsync(email);

                if (loggedInUser != null)
                {
                    loggedInUser.LastLoginAt = DateTime.UtcNow;
                    loggedInUser.LastActivityAt = DateTime.UtcNow;
                    loggedInUser.IsOnline = true;

                    await _userManager.UpdateAsync(loggedInUser);
                }

                await _auditLogService.LogAsync(
                    action: "Login Successful",
                    module: "Account",
                    description: $"Employee {email} logged into FraudGuard.",
                    remarks: "Successful authentication.",
                    status: "Success"
                );

                if (!string.IsNullOrWhiteSpace(returnUrl) &&
                    Url.IsLocalUrl(returnUrl))
                {
                    return Redirect(returnUrl);
                }

                return RedirectToAction("Index", "Dashboard");
            }

            await _auditLogService.LogAsync(
                action: "Login Failed",
                module: "Account",
                description: $"Failed login attempt for {email}.",
                remarks: result.IsLockedOut
                    ? "Account temporarily locked."
                    : "Invalid email or password.",
                status: "Failed"
            );

            if (result.IsLockedOut)
            {
                ModelState.AddModelError("",
                    "Your account is temporarily locked. Please try again later.");

                return View(model);
            }

            ModelState.AddModelError("", "Invalid email or password.");

            return View(model);
        }

        // FORGOT PASSWORD - OPEN PAGE
        [HttpGet]
        public IActionResult ForgotPassword()
        {
            return View(new ForgotPasswordViewModel());
        }

        // FORGOT PASSWORD - SEND OTP
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(
            ForgotPasswordViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var email = model.Email.Trim();

            var user = await _userManager.FindByEmailAsync(email);

            if (user != null)
            {
                var oldOtps = await _context.PasswordResetOtps
                    .Where(x => x.UserId == user.Id && !x.IsUsed)
                    .ToListAsync();

                foreach (var oldOtp in oldOtps)
                    oldOtp.IsUsed = true;

                var otp = RandomNumberGenerator
               .GetInt32(100000, 1000000).ToString();

                var saltBytes = RandomNumberGenerator.GetBytes(16);
                var salt = Convert.ToBase64String(saltBytes);

                var hashBytes = Rfc2898DeriveBytes.Pbkdf2(
                    otp,
                    saltBytes,
                    100000,
                    HashAlgorithmName.SHA256,
                    32);

                var otpRecord = new PasswordResetOtp
                {
                    UserId = user.Id,
                    OtpHash = Convert.ToBase64String(hashBytes),
                    Salt = salt,
                    CreatedAtUtc = DateTime.UtcNow,
                    ExpiresAtUtc = DateTime.UtcNow.AddMinutes(5),
                    FailedAttempts = 0,
                    IsVerified = false,
                    IsUsed = false
                };

                _context.PasswordResetOtps.Add(otpRecord);

                await _context.SaveChangesAsync();

                var message = $@"
                    <div style='font-family:Arial;padding:20px;'>
                        <h2 style='color:#16a34a;'>FraudGuard</h2>
                        <h3>Password Reset Verification</h3>
                        <p>Your OTP is:</p>
                        <h1 style='letter-spacing:8px;color:#16a34a;'>{otp}</h1>
                        <p>This OTP expires in 5 minutes.</p>
                        <p>Never share this OTP with anyone.</p>
                    </div>";

                try
                {
                    await _emailService.SendEmailAsync(
                        email,
                        "FraudGuard Password Reset OTP",
                        message);
                }
                catch
                {
                    otpRecord.IsUsed = true;
                    await _context.SaveChangesAsync();

                    ModelState.AddModelError("",
                        "Unable to send OTP. Please try again later.");

                    return View(model);
                }
            }

            TempData["OtpMessage"] =
                "If the email is registered, an OTP has been sent.";

            return RedirectToAction(
                nameof(VerifyOtp),
                new { email });
        }

        // VERIFY OTP - OPEN PAGE
        [HttpGet]
        public IActionResult VerifyOtp(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
                return RedirectToAction(nameof(ForgotPassword));

            ViewBag.OtpMessage = TempData["OtpMessage"];

            return View(new VerifyOtpViewModel
            {
                Email = email
            });
        }

        // VERIFY OTP - CHECK OTP
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyOtp(
            VerifyOtpViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = await _userManager.FindByEmailAsync(
                model.Email.Trim());

            if (user == null)
            {
                ModelState.AddModelError("",
                    "Invalid or expired OTP.");

                return View(model);
            }

            var otpRecord = await _context.PasswordResetOtps
                .Where(x => x.UserId == user.Id && !x.IsUsed)
                .OrderByDescending(x => x.CreatedAtUtc)
                .FirstOrDefaultAsync();

            if (otpRecord == null ||
                otpRecord.IsVerified ||
                otpRecord.ExpiresAtUtc <= DateTime.UtcNow ||
                otpRecord.FailedAttempts >= 5)
            {
                ModelState.AddModelError("",
                    "OTP is invalid or expired. Request a new OTP.");

                return View(model);
            }

            byte[] saltBytes;
            byte[] storedHash;

            try
            {
                saltBytes = Convert.FromBase64String(otpRecord.Salt);
                storedHash = Convert.FromBase64String(otpRecord.OtpHash);
            }
            catch
            {
                ModelState.AddModelError("",
                    "Invalid OTP record. Request a new OTP.");

                return View(model);
            }

            var enteredHash = Rfc2898DeriveBytes.Pbkdf2(
                model.Otp.Trim(),
                saltBytes,
                100000,
                HashAlgorithmName.SHA256,
                32);

            if (!CryptographicOperations.FixedTimeEquals(
                enteredHash, storedHash))
            {
                otpRecord.FailedAttempts++;

                if (otpRecord.FailedAttempts >= 5)
                    otpRecord.IsUsed = true;

                await _context.SaveChangesAsync();

                ModelState.AddModelError("",
                    "Incorrect OTP. Please try again.");

                return View(model);
            }

            otpRecord.IsVerified = true;
            otpRecord.IsUsed = true;

            await _context.SaveChangesAsync();

            await _auditLogService.LogAsync(
                action: "Password Reset OTP Verified",
                module: "Account",
                description: $"Password reset OTP verified for {user.Email}.",
                remarks: "OTP verification successful."
            );

            var resetToken = await _userManager
                .GeneratePasswordResetTokenAsync(user);

            TempData["PasswordResetToken"] = resetToken;

            return RedirectToAction(
                nameof(ResetPassword),
                new { email = user.Email });
        }

        // RESET PASSWORD - OPEN PAGE
        [HttpGet]
        public IActionResult ResetPassword(string email)
        {
            var token = TempData.Peek("PasswordResetToken") as string;

            if (string.IsNullOrWhiteSpace(token) ||
                string.IsNullOrWhiteSpace(email))
            {
                return RedirectToAction(nameof(ForgotPassword));
            }

            return View(new ResetPasswordViewModel
            {
                Email = email,
                Token = token
            });
        }

        // RESET PASSWORD - SAVE NEW PASSWORD
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(
            ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = await _userManager.FindByEmailAsync(
                model.Email.Trim());

            if (user == null)
            {
                ModelState.AddModelError("",
                    "Unable to reset password.");

                return View(model);
            }

            var result = await _userManager.ResetPasswordAsync(
                user,
                model.Token,
                model.NewPassword);

            if (result.Succeeded)
            {
                TempData.Remove("PasswordResetToken");

                await _auditLogService.LogAsync(
                    action: "Password Reset",
                    module: "Account",
                    description: $"Password reset completed for {user.Email}.",
                    remarks: "Password reset successfully."
                );

                TempData["Success"] =
                    "Password reset successfully. Please login.";

                return RedirectToAction(nameof(Login));
            }

            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);

            return View(model);
        }

        // CHANGE PASSWORD - OPEN PAGE
        [Authorize]
        [HttpGet]
        public IActionResult ChangePassword()
        {
            return View(new ChangePasswordViewModel());
        }

        // CHANGE PASSWORD - SAVE
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(
            ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = await _userManager.GetUserAsync(User);

            if (user == null)
                return RedirectToAction(nameof(Login));

            var result = await _userManager.ChangePasswordAsync(
                user,
                model.CurrentPassword,
                model.NewPassword);

            if (result.Succeeded)
            {
                await _signInManager.RefreshSignInAsync(user);

                await _auditLogService.LogAsync(
                    action: "Password Changed",
                    module: "Account",
                    description: $"Employee {user.Email} changed their password.",
                    remarks: "Password changed successfully."
                );

                TempData["Success"] =
                    "Your password has been changed successfully.";

                return RedirectToAction("Index", "Dashboard");
            }

            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);

            return View(model);
        }

        // SET PASSWORD - OPEN FROM EMAIL LINK
        [HttpGet]
        public async Task<IActionResult> SetPassword(
            string? email,
            string? token)
        {
            if (string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(token))
            {
                return BadRequest("Invalid or missing password setup link.");
            }

            var user = await _userManager.FindByEmailAsync(email);

            if (user == null)
                return NotFound("Account not found.");

            return View(new SetPasswordViewModel
            {
                Email = email,
                Token = token
            });
        }

        // SAVE PASSWORD FROM EMAIL LINK
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetPassword(
            SetPasswordViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = await _userManager.FindByEmailAsync(
                model.Email.Trim());

            if (user == null)
                return NotFound("Account not found.");

            var result = await _userManager.ResetPasswordAsync(
                user,
                model.Token,
                model.Password);

            if (result.Succeeded)
            {
                await _auditLogService.LogAsync(
                    action: "Password Set",
                    module: "Account",
                    description: $"Initial password setup completed for {user.Email}.",
                    remarks: "Password created successfully."
                );

                TempData["Success"] =
                    "Password created successfully. Please login.";

                return RedirectToAction(nameof(Login));
            }

            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);

            return View(model);
        }

        // LOGOUT
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            var email = User.Identity?.Name ?? "Unknown";

            var user = await _userManager.GetUserAsync(User);

            if (user != null)
            {
                user.IsOnline = false;
                user.LastActivityAt = DateTime.UtcNow;

                await _userManager.UpdateAsync(user);
            }

            await _auditLogService.LogAsync(
                action: "Logout",
                module: "Account",
                description: $"Employee {email} logged out.",
                remarks: "User signed out successfully."
            );

            await _signInManager.SignOutAsync();

            return RedirectToAction(nameof(Login));
        }

        // ACCESS DENIED
        public IActionResult AccessDenied()
        {
            return View();
        }
    }

    // REGISTER VIEWMODEL
    public class RegisterViewModel
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = "";

        [Required]
        [StringLength(100, MinimumLength = 8)]
        [DataType(DataType.Password)]
        public string Password { get; set; } = "";

        [Required]
        [DataType(DataType.Password)]
        [Compare("Password")]
        public string ConfirmPassword { get; set; } = "";
    }

    // LOGIN VIEWMODEL
    public class LoginViewModel
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = "";

        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; } = "";

        public bool RememberMe { get; set; }
    }

    // CHANGE PASSWORD VIEWMODEL
    public class ChangePasswordViewModel
    {
        [Required]
        [DataType(DataType.Password)]
        public string CurrentPassword { get; set; } = "";

        [Required]
        [StringLength(100, MinimumLength = 8)]
        [DataType(DataType.Password)]
        public string NewPassword { get; set; } = "";

        [Required]
        [DataType(DataType.Password)]
        [Compare("NewPassword",
            ErrorMessage = "New password and confirm password do not match.")]
        public string ConfirmPassword { get; set; } = "";
    }

    // SET PASSWORD VIEWMODEL
    public class SetPasswordViewModel
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = "";

        [Required]
        public string Token { get; set; } = "";

        [Required]
        [StringLength(100, MinimumLength = 8)]
        [DataType(DataType.Password)]
        public string Password { get; set; } = "";

        [Required]
        [DataType(DataType.Password)]
        [Compare("Password",
            ErrorMessage = "Passwords do not match.")]
        public string ConfirmPassword { get; set; } = "";
    }

    // FORGOT PASSWORD VIEWMODEL
    public class ForgotPasswordViewModel
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = "";
    }

    // VERIFY OTP VIEWMODEL
    public class VerifyOtpViewModel
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = "";

        [Required]
        [StringLength(6, MinimumLength = 6)]
        [RegularExpression(@"^\d{6}$",
            ErrorMessage = "Enter a valid 6-digit OTP.")]
        public string Otp { get; set; } = "";
    }

    // RESET PASSWORD VIEWMODEL
    public class ResetPasswordViewModel
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = "";

        [Required]
        public string Token { get; set; } = "";

        [Required]
        [StringLength(100, MinimumLength = 8)]
        [DataType(DataType.Password)]
        public string NewPassword { get; set; } = "";

        [Required]
        [DataType(DataType.Password)]
        [Compare("NewPassword",
            ErrorMessage = "New password and confirm password do not match.")]
        public string ConfirmPassword { get; set; } = "";
    }
}
