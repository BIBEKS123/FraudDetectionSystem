
using FraudDetection.Api.Data;
using FraudDetection.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FraudDetection.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class VendorsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public VendorsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: api/Vendors
        [HttpGet]
        [Authorize(Roles = "Admin,FinanceManager,Reviewer")]
        public async Task<IActionResult> GetAll()
        {
            var vendors = await _context.Vendors
                .AsNoTracking()
                .OrderByDescending(v => v.CreatedAt)
                .ToListAsync();

            return Ok(vendors);
        }

        // GET: api/Vendors/1
        [HttpGet("{id:int}")]
        [Authorize(Roles = "Admin,FinanceManager,Reviewer")]
        public async Task<IActionResult> GetById(int id)
        {
            var vendor = await _context.Vendors
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.Id == id);

            if (vendor == null)
                return NotFound("Vendor not found.");

            return Ok(vendor);
        }

        // POST: api/Vendors
        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Create(
            [FromBody] VendorRequest request)
        {
            if (HasPartialBankDetails(request))
            {
                return BadRequest(
                    "Enter bank holder name, last 4 account digits and IFSC together.");
            }

            var vendorCode = request.VendorCode.Trim();
            var gstin = NormalizeUpper(request.GSTIN);

            if (await _context.Vendors.AnyAsync(
                v => v.VendorCode == vendorCode))
            {
                return Conflict("Vendor code already exists.");
            }

            if (gstin != null && await _context.Vendors.AnyAsync(
                v => v.GSTIN == gstin))
            {
                return Conflict("GSTIN already registered.");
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
                BankAccountLast4 = request.BankAccountLast4?.Trim(),
                IFSCCode = NormalizeUpper(request.IFSCCode),
                BankDetailsVerified = false,
                BankDetailsUpdatedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                IsActive = true
            };

            _context.Vendors.Add(vendor);
            await _context.SaveChangesAsync();

            return CreatedAtAction(
                nameof(GetById),
                new { id = vendor.Id },
                vendor
            );
        }

        // PUT: api/Vendors/1
        [HttpPut("{id:int}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Update(
            int id,
            [FromBody] VendorRequest request)
        {
            var vendor = await _context.Vendors
                .FirstOrDefaultAsync(v => v.Id == id);

            if (vendor == null)
                return NotFound("Vendor not found.");

            if (HasPartialBankDetails(request))
            {
                return BadRequest(
                    "Enter bank holder name, last 4 account digits and IFSC together.");
            }

            var vendorCode = request.VendorCode.Trim();
            var gstin = NormalizeUpper(request.GSTIN);

            if (await _context.Vendors.AnyAsync(
                v => v.Id != id && v.VendorCode == vendorCode))
            {
                return Conflict("Vendor code already exists.");
            }

            if (gstin != null && await _context.Vendors.AnyAsync(
                v => v.Id != id && v.GSTIN == gstin))
            {
                return Conflict("GSTIN already registered.");
            }

            bool bankChanged =
                vendor.BankAccountHolderName != request.BankAccountHolderName?.Trim() ||
                vendor.BankAccountLast4 != request.BankAccountLast4?.Trim() ||
                vendor.IFSCCode != NormalizeUpper(request.IFSCCode);

            vendor.VendorCode = vendorCode;
            vendor.VendorName = request.VendorName.Trim();
            vendor.GSTIN = gstin;
            vendor.Email = request.Email?.Trim();
            vendor.Phone = request.Phone?.Trim();
            vendor.BankAccountHolderName =
                request.BankAccountHolderName?.Trim();
            vendor.BankAccountLast4 = request.BankAccountLast4?.Trim();
            vendor.IFSCCode = NormalizeUpper(request.IFSCCode);

            if (bankChanged)
            {
                vendor.BankDetailsVerified = false;
                vendor.BankDetailsUpdatedAt = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();

            return Ok(new
            {
                Message = "Vendor updated successfully.",
                Vendor = vendor
            });
        }

        // PATCH: api/Vendors/1/deactivate
        [HttpPatch("{id:int}/deactivate")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Deactivate(int id)
        {
            var vendor = await _context.Vendors
                .FirstOrDefaultAsync(v => v.Id == id);

            if (vendor == null)
                return NotFound("Vendor not found.");

            vendor.IsActive = false;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                Message = "Vendor deactivated successfully."
            });
        }

        // MVC: /Vendors
        [HttpGet("/Vendors")]
        [ApiExplorerSettings(IgnoreApi = true)]
        [Authorize(Roles = "Admin,FinanceManager,Reviewer")]
        public async Task<IActionResult> Index()
        {
            var vendors = await _context.Vendors
                .AsNoTracking()
                .OrderByDescending(v => v.CreatedAt)
                .ToListAsync();

            return View("~/Views/Vendors/Index.cshtml", vendors);
        }

        private static string? NormalizeUpper(string? value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? null
                : value.Trim().ToUpperInvariant();
        }

        private static bool HasPartialBankDetails(VendorRequest request)
        {
            bool hasAny =
                !string.IsNullOrWhiteSpace(request.BankAccountHolderName) ||
                !string.IsNullOrWhiteSpace(request.BankAccountLast4) ||
                !string.IsNullOrWhiteSpace(request.IFSCCode);

            bool hasAll =
                !string.IsNullOrWhiteSpace(request.BankAccountHolderName) &&
                !string.IsNullOrWhiteSpace(request.BankAccountLast4) &&
                !string.IsNullOrWhiteSpace(request.IFSCCode);

            return hasAny && !hasAll;
        }
    }
}
