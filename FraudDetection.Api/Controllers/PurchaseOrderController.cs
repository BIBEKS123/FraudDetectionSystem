
using FraudDetection.Api.Data;
using FraudDetection.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FraudDetection.Api.Controllers
{
    [Authorize]
    public class PurchaseOrderController : Controller
    {
        private readonly ApplicationDbContext _context;

        public PurchaseOrderController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Purchase Order List
        [Authorize(Roles = "Admin,FinanceManager,Reviewer")]
        public async Task<IActionResult> Index()
        {
            var orders = await _context.PurchaseOrders
                .Include(p => p.Vendor)
                .AsNoTracking()
                .OrderByDescending(p => p.CreatedAt)
                .ToListAsync();

            return View(orders);
        }

        // Create Form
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

        // Save Purchase Order
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(PurchaseOrder order)
        {
            var vendor = await _context.Vendors
                .FirstOrDefaultAsync(v =>
                    v.Id == order.VendorId && v.IsActive);

            if (vendor == null)
                ModelState.AddModelError(
                    "VendorId", "Select an active vendor.");

            if (order.TotalAmount <= 0)
                ModelState.AddModelError(
                    "TotalAmount", "Amount must be greater than zero.");

            if (ModelState.IsValid)
            {
                var poNumber = order.PONumber.Trim();

                var exists = await _context.PurchaseOrders
                    .AnyAsync(p => p.PONumber == poNumber);

                if (exists)
                    ModelState.AddModelError(
                        "PONumber", "PO number already exists.");
            }

            if (!ModelState.IsValid)
            {
                ViewBag.Vendors = await _context.Vendors
                    .Where(v => v.IsActive)
                    .OrderBy(v => v.VendorName)
                    .ToListAsync();

                return View(order);
            }

            order.PONumber = order.PONumber.Trim();
            order.Status = "Open";
            order.CreatedAt = DateTime.UtcNow;

            _context.PurchaseOrders.Add(order);
            await _context.SaveChangesAsync();

            TempData["Success"] =
                "Purchase Order created successfully.";

            return RedirectToAction(nameof(Index));
        }
    }
}
