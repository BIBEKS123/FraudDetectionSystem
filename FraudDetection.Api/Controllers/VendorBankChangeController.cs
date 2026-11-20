
using FraudDetection.Api.Data;
using FraudDetection.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FraudDetection.Api.Controllers
{
    [Authorize]
    public class VendorBankChangeController : Controller
    {
        private readonly ApplicationDbContext _context;

        public VendorBankChangeController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Request bank change: Admin and FinanceManager
        [Authorize(Roles = "Admin,FinanceManager")]
        [HttpGet]
        public async Task<IActionResult> Create(int vendorId)
        {
            var vendor = await _context.Vendors
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.Id == vendorId);

            if (vendor == null)
                return NotFound("Vendor not found.");

            if (!vendor.IsActive)
                return BadRequest("Inactive vendor cannot request bank changes.");

            if (string.IsNullOrWhiteSpace(vendor.BankAccountLast4) ||
                string.IsNullOrWhiteSpace(vendor.BankAccountHolderName) ||
                string.IsNullOrWhiteSpace(vendor.IFSCCode))
            {
                return BadRequest("Vendor must have existing bank details first.");
            }

            var request = new VendorBankChangeRequest
            {
                VendorId = vendor.Id,
                OldAccountHolderName = vendor.BankAccountHolderName,
                OldAccountLast4 = vendor.BankAccountLast4
            };

            return View("~/Views/VendorBankChange/Create.cshtml", request);
        }

        // Save bank change request
        [Authorize(Roles = "Admin,FinanceManager")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            VendorBankChangeRequest request)
        {
            var vendor = await _context.Vendors
                .FirstOrDefaultAsync(v => v.Id == request.VendorId);

            if (vendor == null)
                return NotFound("Vendor not found.");

            if (!vendor.IsActive)
                return BadRequest("Inactive vendors cannot request bank changes.");

            if (string.IsNullOrWhiteSpace(vendor.BankAccountLast4) ||
                string.IsNullOrWhiteSpace(vendor.IFSCCode) ||
                string.IsNullOrWhiteSpace(vendor.BankAccountHolderName))
            {
                return BadRequest(
                    "Existing bank details must be registered before requesting a change.");
            }

            request.OldAccountHolderName = vendor.BankAccountHolderName;
            request.OldAccountLast4 = vendor.BankAccountLast4;

            request.NewIFSCCode =
                request.NewIFSCCode.Trim().ToUpperInvariant();

            ModelState.Remove(nameof(request.OldAccountHolderName));
            ModelState.Remove(nameof(request.OldAccountLast4));
            ModelState.Remove(nameof(request.NewIFSCCode));

            if (!TryValidateModel(request))
                return BadRequest(ModelState);

            bool sameAccount =
                vendor.BankAccountLast4 == request.NewAccountLast4 &&
                vendor.IFSCCode.Equals(
                    request.NewIFSCCode,
                    StringComparison.OrdinalIgnoreCase) &&
                vendor.BankAccountHolderName.Equals(
                    request.NewAccountHolderName.Trim(),
                    StringComparison.OrdinalIgnoreCase);

            if (sameAccount)
                return BadRequest("New bank details are same as existing details.");

            bool pendingExists = await _context.VendorBankChangeRequests
                .AnyAsync(r =>
                    r.VendorId == vendor.Id &&
                    r.Status == "Pending");

            if (pendingExists)
                return BadRequest(
                    "This vendor already has a pending bank change request.");

            var bankRequest = new VendorBankChangeRequest
            {
                VendorId = vendor.Id,
                OldAccountHolderName = vendor.BankAccountHolderName,
                OldAccountLast4 = vendor.BankAccountLast4,
                NewAccountHolderName = request.NewAccountHolderName.Trim(),
                NewAccountLast4 = request.NewAccountLast4.Trim(),
                NewIFSCCode = request.NewIFSCCode,
                ChangeReason = request.ChangeReason.Trim(),
                Status = "Pending",
                RequestedAt = DateTime.UtcNow
            };

            _context.VendorBankChangeRequests.Add(bankRequest);

            await _context.SaveChangesAsync();

            TempData["Success"] =
                "Bank change request submitted for verification.";

            return Redirect("/VendorManagement/Index");
        }

        // View all requests
        [Authorize(Roles = "Admin,FinanceManager,Reviewer")]
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var requests = await _context.VendorBankChangeRequests
                .Include(r => r.Vendor)
                .AsNoTracking()
                .OrderByDescending(r => r.RequestedAt)
                .ToListAsync();

            return View("~/Views/VendorBankChange/Index.cshtml", requests);
        }

        // Approve: Admin only
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id)
        {
            var request = await _context.VendorBankChangeRequests
                .Include(r => r.Vendor)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (request == null)
                return NotFound();

            if (request.Status != "Pending")
            {
                TempData["Error"] = "This request has already been reviewed.";
                return RedirectToAction(nameof(Index));
            }

            if (request.Vendor == null || !request.Vendor.IsActive)
            {
                TempData["Error"] = "Vendor not found or inactive.";
                return RedirectToAction(nameof(Index));
            }

            request.Vendor.BankAccountHolderName = request.NewAccountHolderName;
            request.Vendor.BankAccountLast4 = request.NewAccountLast4;
            request.Vendor.IFSCCode = request.NewIFSCCode;
            request.Vendor.BankDetailsVerified = false;
            request.Vendor.BankDetailsUpdatedAt = DateTime.UtcNow;

            request.Status = "Approved";
            request.ReviewedAt = DateTime.UtcNow;
            request.ReviewedBy = User.Identity?.Name ?? "Unknown";
            request.ReviewRemarks = "Approved by authorized Admin.";

            await _context.SaveChangesAsync();

            TempData["Success"] = "Bank change request approved.";

            return RedirectToAction(nameof(Index));
        }

        // Reject: Admin only
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(int id)
        {
            var request = await _context.VendorBankChangeRequests
                .FirstOrDefaultAsync(r => r.Id == id);

            if (request == null)
                return NotFound();

            if (request.Status != "Pending")
            {
                TempData["Error"] = "This request has already been reviewed.";
                return RedirectToAction(nameof(Index));
            }

            request.Status = "Rejected";
            request.ReviewedAt = DateTime.UtcNow;
            request.ReviewedBy = User.Identity?.Name ?? "Unknown";
            request.ReviewRemarks = "Rejected by authorized Admin.";

            await _context.SaveChangesAsync();

            TempData["Success"] = "Bank change request rejected.";

            return RedirectToAction(nameof(Index));
        }

        // View history
        [Authorize(Roles = "Admin,FinanceManager,Reviewer")]
        [HttpGet]
        public async Task<IActionResult> History()
        {
            var history = await _context.VendorBankChangeRequests
                .Include(r => r.Vendor)
                .AsNoTracking()
                .Where(r => r.Status == "Approved" || r.Status == "Rejected")
                .OrderByDescending(r => r.ReviewedAt)
                .ToListAsync();

            return View("~/Views/VendorBankChange/History.cshtml", history);
        }
    }
}
