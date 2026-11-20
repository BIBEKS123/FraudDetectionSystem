
using FraudDetection.Api.Data;
using FraudDetection.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FraudDetection.Api.Controllers
{
    [Authorize]
    public class InvoiceController : Controller
    {
        private readonly ApplicationDbContext _context;

        public InvoiceController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Display all invoices
        [Authorize(Roles = "Admin,FinanceManager,Reviewer")]
        public async Task<IActionResult> Index()
        {
            var invoices = await _context.Invoices
                .Include(i => i.Vendor)
                .AsNoTracking()
                .OrderByDescending(i => i.CreatedAt)
                .ToListAsync();

            return View(invoices);
        }

        // Open invoice form
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            ViewBag.Vendors = await _context.Vendors
                .Where(v => v.IsActive)
                .OrderBy(v => v.VendorName)
                .ToListAsync();

            return View();
        }

        // Save invoice and detect duplicates
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Invoice invoice)
        {
            var vendor = await _context.Vendors
                .FirstOrDefaultAsync(v =>
                    v.Id == invoice.VendorId && v.IsActive);

            if (vendor == null)
            {
                ModelState.AddModelError(
                    "VendorId", "Please select an active vendor.");
            }

            if (invoice.Amount <= 0)
            {
                ModelState.AddModelError(
                    "Amount", "Amount must be greater than zero.");
            }

            if (!ModelState.IsValid)
            {
                ViewBag.Vendors = await _context.Vendors
                    .Where(v => v.IsActive)
                    .OrderBy(v => v.VendorName)
                    .ToListAsync();

                return View(invoice);
            }

            var normalizedNumber = invoice.InvoiceNumber.Trim();

            var existingInvoice = await _context.Invoices
                .Where(i => i.VendorId == invoice.VendorId)
                .FirstOrDefaultAsync(i =>
                    i.InvoiceNumber.ToUpper() ==
                    normalizedNumber.ToUpper());

            invoice.InvoiceNumber = normalizedNumber;
            invoice.CreatedAt = DateTime.UtcNow;
            invoice.Status = existingInvoice == null
                ? "Received"
                : "Duplicate Review";

            invoice.IsDuplicate = existingInvoice != null;
            invoice.DuplicateOfInvoiceId = existingInvoice?.Id;

            _context.Invoices.Add(invoice);
            await _context.SaveChangesAsync();

            TempData["Success"] = invoice.IsDuplicate
                ? "Duplicate invoice detected! Sent for review."
                : "Invoice added successfully.";

            return RedirectToAction(nameof(Index));
        }

        // Invoice details
        [Authorize(Roles = "Admin,FinanceManager,Reviewer")]
        public async Task<IActionResult> Details(int id)
        {
            var invoice = await _context.Invoices
                .Include(i => i.Vendor)
                .FirstOrDefaultAsync(i => i.Id == id);

            if (invoice == null)
                return NotFound();

            Invoice? originalInvoice = null;

            if (invoice.DuplicateOfInvoiceId.HasValue)
            {
                originalInvoice = await _context.Invoices
                    .Include(i => i.Vendor)
                    .FirstOrDefaultAsync(i =>
                        i.Id == invoice.DuplicateOfInvoiceId.Value);
            }

            ViewBag.OriginalInvoice = originalInvoice;

            return View(invoice);
        }

        // Review duplicate invoice
        [Authorize(Roles = "Admin,FinanceManager")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReviewDuplicate(
            int id, string decision)
        {
            var invoice = await _context.Invoices
                .FirstOrDefaultAsync(i => i.Id == id);

            if (invoice == null)
                return NotFound();

            if (!invoice.IsDuplicate ||
                invoice.Status != "Duplicate Review")
            {
                return BadRequest(
                    "This invoice is not awaiting duplicate review.");
            }

            if (decision == "Confirm")
            {
                invoice.Status = "Confirmed Duplicate";
            }
            else if (decision == "Clear")
            {
                invoice.Status = "Cleared - Not Duplicate";
            }
            else
            {
                return BadRequest("Invalid review decision.");
            }

            await _context.SaveChangesAsync();

            TempData["Success"] =
                "Duplicate review completed successfully.";

            return RedirectToAction(nameof(Details), new { id });
        }
    }
}
