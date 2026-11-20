
using FraudDetection.Api.Data;
using FraudDetection.Api.Models;
using FraudDetection.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text.Encodings.Web;

namespace FraudDetection.Api.Controllers
{
    [Authorize(Roles = "Admin,FinanceManager")]
    public class UserManagementController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly EmailService _emailService;
        private readonly AuditLogService _auditLogService;
        private readonly ApplicationDbContext _context;

        public UserManagementController(
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            EmailService emailService,
            AuditLogService auditLogService,
            ApplicationDbContext context)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _emailService = emailService;
            _auditLogService = auditLogService;
            _context = context;
        }

        // USER LIST + SEARCH + ROLE FILTER + ACTIVITY MONITORING
        public async Task<IActionResult> Index(string? search, string? role)
        {
            var users = await _userManager.Users.ToListAsync();
            var userList = new List<UserRoleViewModel>();

            var currentTime = DateTime.UtcNow;
            var onlineThreshold = currentTime.AddMinutes(-2);

            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);

                bool isActive = !user.LockoutEnd.HasValue ||
                    user.LockoutEnd.Value <= DateTimeOffset.UtcNow;

                bool isOnline = user.LastActivityAt.HasValue &&
                    user.LastActivityAt.Value >= onlineThreshold &&
                    isActive;

                userList.Add(new UserRoleViewModel
                {
                    Id = user.Id,
                    Email = user.Email ?? "",
                    CurrentRole = roles.FirstOrDefault() ?? "No Role",
                    IsActive = isActive,

                    LastLoginAt = user.LastLoginAt,
                    LastActivityAt = user.LastActivityAt,
                    IsOnline = isOnline
                });
            }

            // SEARCH FILTER
            if (!string.IsNullOrWhiteSpace(search))
            {
                userList = userList.Where(u =>
                    u.Email.Contains(
                        search.Trim(),
                        StringComparison.OrdinalIgnoreCase
                    )).ToList();
            }

            // ROLE FILTER
            if (!string.IsNullOrWhiteSpace(role) && role != "All")
            {
                userList = userList.Where(u =>
                    u.CurrentRole == role).ToList();
            }

            // ROLE COUNTS
            var admins = await _userManager.GetUsersInRoleAsync("Admin");
            var managers = await _userManager.GetUsersInRoleAsync("FinanceManager");
            var reviewers = await _userManager.GetUsersInRoleAsync("Reviewer");

            // VIEW MODEL
            var model = new UserManagementViewModel
            {
                Users = userList,
                TotalUsers = users.Count,
                AdminCount = admins.Count,
                FinanceManagerCount = managers.Count,
                ReviewerCount = reviewers.Count,
                Search = search ?? "",
                RoleFilter = role ?? "All"
            };

            return View(model);
        }

        // EMPLOYEE ACTIVITY HISTORY - ADMIN ONLY
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> ActivityHistory(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
                return BadRequest();

            var user = await _userManager.FindByIdAsync(userId);

            if (user == null)
                return NotFound();

            var email = user.Email ?? "";

            var logs = await _context.AuditLogs
                .Where(x => x.Description != null &&
                            x.Description.Contains(email))
                .OrderByDescending(x => x.CreatedAt)
                .Take(100)
                .ToListAsync();

            ViewBag.EmployeeEmail = email;
            ViewBag.UserId = user.Id;

            return View(logs);
        }

        // CREATE USER
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateUser(string email, string role)
        {
            email = email?.Trim() ?? "";

            if (string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(role))
            {
                TempData["Error"] = "Email and Role are required.";
                return RedirectToAction(nameof(Index));
            }

            bool isAdmin = User.IsInRole("Admin");
            bool isFinanceManager = User.IsInRole("FinanceManager");

            if (!isAdmin && !isFinanceManager)
            {
                TempData["Error"] = "Unauthorized access.";
                return RedirectToAction(nameof(Index));
            }

            var allowedRoles = isAdmin
                ? new[] { "Admin", "FinanceManager", "Reviewer" }
                : new[] { "FinanceManager", "Reviewer" };

            if (!allowedRoles.Contains(role))
            {
                TempData["Error"] = "You are not authorized to assign this role.";
                return RedirectToAction(nameof(Index));
            }

            if (!await _roleManager.RoleExistsAsync(role))
            {
                TempData["Error"] = "Selected role does not exist.";
                return RedirectToAction(nameof(Index));
            }

            var existingUser = await _userManager.FindByEmailAsync(email);

            if (existingUser != null)
            {
                TempData["Error"] = "This email is already registered.";
                return RedirectToAction(nameof(Index));
            }

            var randomPart = Convert.ToBase64String(
                RandomNumberGenerator.GetBytes(18));

            var temporaryPassword = "Fg@" + randomPart + "aA1!";

            var newUser = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = false,
                IsOnline = false,
                LastLoginAt = null,
                LastActivityAt = null
            };

            var createResult = await _userManager.CreateAsync(
                newUser, temporaryPassword);

            if (!createResult.Succeeded)
            {
                TempData["Error"] = string.Join(" | ",
                    createResult.Errors.Select(e => e.Description));

                return RedirectToAction(nameof(Index));
            }

            var roleResult = await _userManager.AddToRoleAsync(newUser, role);

            if (!roleResult.Succeeded)
            {
                await _userManager.DeleteAsync(newUser);

                TempData["Error"] = string.Join(" | ",
                    roleResult.Errors.Select(e => e.Description));

                return RedirectToAction(nameof(Index));
            }

            try
            {
                var safeEmail = HtmlEncoder.Default.Encode(email);
                var safeRole = HtmlEncoder.Default.Encode(role);
                var safePassword = HtmlEncoder.Default.Encode(temporaryPassword);

                var emailMessage = $@"
                <div style='font-family:Arial;padding:25px;background:#f4f7f4;border-radius:12px;'>
                    <h2 style='color:#166534;'>Welcome to FraudGuard Enterprise</h2>
                    <p>Your employee account has been created successfully.</p>
                    <p><b>Email:</b> {safeEmail}</p>
                    <p><b>Role:</b> {safeRole}</p>
                    <p><b>Temporary Password:</b></p>
                    <div style='background:#ffffff;padding:15px;border:1px solid #cccccc;border-radius:7px;font-size:18px;'>
                        {safePassword}
                    </div>
                    <p>Use this temporary password to log in.</p>
                    <p style='color:#b91c1c;'>You must change this password immediately after your first login.</p>
                    <p>FraudGuard Enterprise</p>
                </div>";

                await _emailService.SendEmailAsync(
                    email,
                    "Your FraudGuard Employee Account",
                    emailMessage);

                await _auditLogService.LogAsync(
                    action: "Employee Created",
                    module: "User Management",
                    description: $"Employee account created for {email}.",
                    remarks: $"Assigned role: {role}",
                    newStatus: "Active");

                TempData["Success"] =
                    $"Employee account created. Temporary password sent to {email}.";
            }
            catch (Exception)
            {
                await _userManager.DeleteAsync(newUser);

                await _auditLogService.LogAsync(
                    action: "Employee Creation Failed",
                    module: "User Management",
                    description: $"Employee creation rolled back for {email} because email delivery failed.",
                    remarks: "Email delivery failed. Account was deleted.",
                    status: "Failed");

                TempData["Error"] =
                    "Email delivery failed. Employee account was not retained. Please check email settings and try again.";
            }

            return RedirectToAction(nameof(Index));
        }

        // CHANGE ROLE - ADMIN ONLY
        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangeRole(string userId, string newRole)
        {
            var allowedRoles = new[] { "Admin", "FinanceManager", "Reviewer" };

            if (string.IsNullOrWhiteSpace(userId) ||
                string.IsNullOrWhiteSpace(newRole) ||
                !allowedRoles.Contains(newRole))
            {
                TempData["Error"] = "Invalid user or role.";
                return RedirectToAction(nameof(Index));
            }

            var user = await _userManager.FindByIdAsync(userId);

            if (user == null)
            {
                TempData["Error"] = "User not found.";
                return RedirectToAction(nameof(Index));
            }

            var currentUserId = _userManager.GetUserId(User);

            if (user.Id == currentUserId && newRole != "Admin")
            {
                TempData["Error"] = "You cannot remove your own Admin role.";
                return RedirectToAction(nameof(Index));
            }

            if (!await _roleManager.RoleExistsAsync(newRole))
            {
                TempData["Error"] = "Selected role does not exist.";
                return RedirectToAction(nameof(Index));
            }

            var currentRoles = await _userManager.GetRolesAsync(user);

            if (currentRoles.Contains(newRole))
            {
                TempData["Success"] = "User already has this role.";
                return RedirectToAction(nameof(Index));
            }

            if (currentRoles.Contains("Admin") && newRole != "Admin")
            {
                var admins = await _userManager.GetUsersInRoleAsync("Admin");

                if (admins.Count <= 1)
                {
                    TempData["Error"] = "Cannot remove the last Admin.";
                    return RedirectToAction(nameof(Index));
                }
            }

            var previousRole = string.Join(", ", currentRoles);

            var removeResult = await _userManager.RemoveFromRolesAsync(
                user, currentRoles);

            if (!removeResult.Succeeded)
            {
                TempData["Error"] = string.Join(" | ",
                    removeResult.Errors.Select(e => e.Description));

                return RedirectToAction(nameof(Index));
            }

            var addResult = await _userManager.AddToRoleAsync(user, newRole);

            if (!addResult.Succeeded)
            {
                if (currentRoles.Any())
                    await _userManager.AddToRolesAsync(user, currentRoles);

                TempData["Error"] = string.Join(" | ",
                    addResult.Errors.Select(e => e.Description));

                return RedirectToAction(nameof(Index));
            }

            await _auditLogService.LogAsync(
                action: "Employee Role Changed",
                module: "User Management",
                description: $"Role changed for employee {user.Email}.",
                previousStatus: previousRole,
                newStatus: newRole,
                remarks: "Employee role updated successfully.");

            TempData["Success"] = $"Role changed successfully to {newRole}.";

            return RedirectToAction(nameof(Index));
        }

        // DEACTIVATE EMPLOYEE - ADMIN ONLY
        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Deactivate(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);

            if (user == null)
            {
                TempData["Error"] = "Employee not found.";
                return RedirectToAction(nameof(Index));
            }

            if (user.Id == _userManager.GetUserId(User))
            {
                TempData["Error"] = "You cannot deactivate your own account.";
                return RedirectToAction(nameof(Index));
            }

            var roles = await _userManager.GetRolesAsync(user);

            if (roles.Contains("Admin"))
            {
                var admins = await _userManager.GetUsersInRoleAsync("Admin");

                if (admins.Count <= 1)
                {
                    TempData["Error"] = "Cannot deactivate the last Admin.";
                    return RedirectToAction(nameof(Index));
                }
            }

            await _userManager.SetLockoutEnabledAsync(user, true);

            var result = await _userManager.SetLockoutEndDateAsync(
                user, DateTimeOffset.MaxValue);

            if (result.Succeeded)
            {
                user.IsOnline = false;
                await _userManager.UpdateAsync(user);

                await _auditLogService.LogAsync(
                    action: "Employee Deactivated",
                    module: "User Management",
                    description: $"Employee {user.Email} was deactivated.",
                    previousStatus: "Active",
                    newStatus: "Inactive",
                    remarks: "Employee account access disabled.");
            }

            TempData[result.Succeeded ? "Success" : "Error"] =
                result.Succeeded
                    ? "Employee deactivated successfully."
                    : "Unable to deactivate employee.";

            return RedirectToAction(nameof(Index));
        }

        // ACTIVATE EMPLOYEE - ADMIN ONLY
        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Activate(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);

            if (user == null)
            {
                TempData["Error"] = "Employee not found.";
                return RedirectToAction(nameof(Index));
            }

            await _userManager.SetLockoutEnabledAsync(user, true);

            var result = await _userManager.SetLockoutEndDateAsync(user, null);

            if (result.Succeeded)
            {
                await _auditLogService.LogAsync(
                    action: "Employee Activated",
                    module: "User Management",
                    description: $"Employee {user.Email} was activated.",
                    previousStatus: "Inactive",
                    newStatus: "Active",
                    remarks: "Employee account access restored.");
            }

            TempData[result.Succeeded ? "Success" : "Error"] =
                result.Succeeded
                    ? "Employee activated successfully."
                    : "Unable to activate employee.";

            return RedirectToAction(nameof(Index));
        }

        // FULL DELETE - ADMIN ONLY
        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteUser(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);

            if (user == null)
            {
                TempData["Error"] = "Employee not found.";
                return RedirectToAction(nameof(Index));
            }

            if (user.Id == _userManager.GetUserId(User))
            {
                TempData["Error"] = "You cannot delete your own account.";
                return RedirectToAction(nameof(Index));
            }

            var roles = await _userManager.GetRolesAsync(user);

            if (roles.Contains("Admin"))
            {
                var admins = await _userManager.GetUsersInRoleAsync("Admin");

                if (admins.Count <= 1)
                {
                    TempData["Error"] = "Cannot delete the last Admin.";
                    return RedirectToAction(nameof(Index));
                }
            }

            var deletedEmail = user.Email ?? "Unknown";
            var deletedRoles = string.Join(", ", roles);
            var deletedUserId = user.Id;

            var result = await _userManager.DeleteAsync(user);

            if (result.Succeeded)
            {
                await _auditLogService.LogAsync(
                    action: "Employee Permanently Deleted",
                    module: "User Management",
                    description: $"Employee {deletedEmail} was permanently deleted. Employee ID: {deletedUserId}",
                    previousStatus: "Active/Inactive",
                    newStatus: "Deleted",
                    remarks: $"Deleted employee roles: {deletedRoles}");
            }

            TempData[result.Succeeded ? "Success" : "Error"] =
                result.Succeeded
                    ? "Employee account permanently deleted."
                    : string.Join(" | ", result.Errors.Select(e => e.Description));

            return RedirectToAction(nameof(Index));
        }
    }

    // VIEW MODELS
    public class UserRoleViewModel
    {
        public string Id { get; set; } = "";
        public string Email { get; set; } = "";
        public string CurrentRole { get; set; } = "";
        public bool IsActive { get; set; }

        public DateTime? LastLoginAt { get; set; }
        public DateTime? LastActivityAt { get; set; }
        public bool IsOnline { get; set; }
    }

    public class UserManagementViewModel
    {
        public List<UserRoleViewModel> Users { get; set; } = new();
        public int TotalUsers { get; set; }
        public int AdminCount { get; set; }
        public int FinanceManagerCount { get; set; }
        public int ReviewerCount { get; set; }
        public string Search { get; set; } = "";
        public string RoleFilter { get; set; } = "All";
    }
}