
using FraudDetection.Api.Data;
using FraudDetection.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FraudDetection.Api.Controllers
{
    [Authorize]
    public class VendorManagementController : Controller
    {
        private readonly ApplicationDbContext _context;

        public VendorManagementController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Vendor list: Admin, FinanceManager, Reviewer
        [Authorize(Roles = "Admin,FinanceManager,Reviewer")]
        public async Task<IActionResult> Index()
        {
            var vendors = await _context.Vendors
                .AsNoTracking()
                .OrderByDescending(v => v.CreatedAt)
                .ToListAsync();

            return View(vendors);
        }

        // Add vendor page: Admin only
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public IActionResult Create()
        {
            return View(new VendorRequest());
        }

        // Save vendor: Admin only
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(VendorRequest request)
        {
            bool hasAnyBankDetail =
                !string.IsNullOrWhiteSpace(request.BankAccountHolderName) ||
                !string.IsNullOrWhiteSpace(request.BankAccountLast4) ||
                !string.IsNullOrWhiteSpace(request.IFSCCode);

            bool hasAllBankDetails =
                !string.IsNullOrWhiteSpace(request.BankAccountHolderName) &&
                !string.IsNullOrWhiteSpace(request.BankAccountLast4) &&
                !string.IsNullOrWhiteSpace(request.IFSCCode);

            if (hasAnyBankDetail && !hasAllBankDetails)
            {
                ModelState.AddModelError(
                    "",
                    "Enter bank holder name, last 4 account digits and IFSC together."
                );
            }

            if (!ModelState.IsValid)
                return View(request);

            string vendorCode = request.VendorCode.Trim();
            string? gstin = NormalizeUpper(request.GSTIN);

            bool codeExists = await _context.Vendors
                .AnyAsync(v => v.VendorCode == vendorCode);

            if (codeExists)
            {
                ModelState.AddModelError(
                    nameof(request.VendorCode),
                    "Vendor code already exists."
                );

                return View(request);
            }

            if (gstin != null)
            {
                bool gstinExists = await _context.Vendors
                    .AnyAsync(v => v.GSTIN == gstin);

                if (gstinExists)
                {
                    ModelState.AddModelError(
                        nameof(request.GSTIN),
                        "GSTIN already registered."
                    );

                    return View(request);
                }
            }

            var vendor = new Vendor
            {
                VendorCode = vendorCode,
                VendorName = request.VendorName.Trim(),
                GSTIN = gstin,
                Email = request.Email?.Trim(),
                Phone = request.Phone?.Trim(),

                BankAccountHolderName =
                    request.BankAccountHolderName?.Trim(),

                BankAccountLast4 =
                    request.BankAccountLast4?.Trim(),

                IFSCCode = NormalizeUpper(request.IFSCCode),

                BankDetailsVerified = false,
                BankDetailsUpdatedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                IsActive = true
            };

            _context.Vendors.Add(vendor);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Vendor added successfully!";

            return RedirectToAction(nameof(Index));
        }

        // Deactivate vendor: Admin only
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Deactivate(int id)
        {
            var vendor = await _context.Vendors
                .FirstOrDefaultAsync(v => v.Id == id);

            if (vendor == null)
                return NotFound();

            vendor.IsActive = false;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Vendor deactivated successfully!";

            return RedirectToAction(nameof(Index));
        }

        private static string? NormalizeUpper(string? value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? null
                : value.Trim().ToUpperInvariant();
        }
    }
}
