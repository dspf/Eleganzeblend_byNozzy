using Eleganzeblend_byNozzy.Data;
using Eleganzeblend_byNozzy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Security.Claims;

namespace Eleganzeblend_byNozzy.Controllers
{
    [Authorize(Roles = "Customer")]
    public class CustomerController : Controller
    {
        private readonly ApplicationDbContext _context;

        public CustomerController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Browse all products
        [AllowAnonymous] // Allow browsing without login
        public async Task<IActionResult> Browse(int? categoryId)
        {
            var products = _context.Products
                .Include(p => p.Category) // Use lambda include
                .Where(p => p.Stock > 0) // Only show products in stock
                .AsQueryable();

            if (categoryId.HasValue)
                products = products.Where(p => p.CategoryId == categoryId.Value);

            // Get categories for filter dropdown
            ViewBag.Categories = await _context.Categories.ToListAsync();
            ViewBag.SelectedCategoryId = categoryId;

            return View(await products.OrderByDescending(p => p.Featured).ThenBy(p => p.Name).ToListAsync());
        }

        // Product details
        [AllowAnonymous]
        public async Task<IActionResult> Details(int id)
        {
            var product = await _context.Products
                .Include(p => p.Category) // Use lambda include
                .FirstOrDefaultAsync(p => p.Id == id);

            if (product == null)
                return NotFound();

            // Check if product is in stock
            ViewBag.IsInStock = product.Stock > 0;
            ViewBag.MaxQuantity = Math.Min(product.Stock, 10); // Limit to 10 or available stock

            return View(product);
        }

        // Dashboard: Show all orders for logged-in customer
        public async Task<IActionResult> Dashboard()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var orders = await _context.Orders
                .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Product) // Use ThenInclude for nested properties
                .Where(o => o.CustomerId == userId)
                .OrderByDescending(o => o.OrderDate)
                .Take(10) // Show only recent 10 orders
                .ToListAsync();

            // Calculate dashboard statistics
            ViewBag.TotalOrders = await _context.Orders.CountAsync(o => o.CustomerId == userId);
            ViewBag.PendingOrders = await _context.Orders.CountAsync(o => o.CustomerId == userId && o.PaymentStatus == "Pending");
            ViewBag.CompletedOrders = await _context.Orders.CountAsync(o => o.CustomerId == userId && o.PaymentStatus == "Paid");

            return View(orders);
        }

        // View all orders
        public async Task<IActionResult> Orders()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var orders = await _context.Orders
                .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Product) // Use ThenInclude for nested properties
                .Where(o => o.CustomerId == userId)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            return View(orders);
        }

        // View specific order details
        public async Task<IActionResult> OrderDetails(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var order = await _context.Orders
                .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Product) // Use ThenInclude for nested properties
                .FirstOrDefaultAsync(o => o.Id == id && o.CustomerId == userId);

            if (order == null)
                return NotFound();

            // Calculate delivery progress
            ViewBag.DeliveryProgress = CalculateDeliveryProgress(order);
            ViewBag.EstimatedDelivery = order.EstimatedDeliveryDate?.ToString("dd MMM yyyy") ?? "Not available";

            return View(order);
        }

        // Track specific order
        public async Task<IActionResult> Track(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var order = await _context.Orders
                .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Product) // Use ThenInclude for nested properties
                .FirstOrDefaultAsync(o => o.Id == id && o.CustomerId == userId);

            if (order == null)
                return NotFound();

            // Get tracking timeline
            ViewBag.TrackingTimeline = GetTrackingTimeline(order);
            ViewBag.EstimatedDelivery = order.EstimatedDeliveryDate?.ToString("dd MMM yyyy") ?? "Not available";

            return View(order);
        }

        // Customer profile
        public async Task<IActionResult> Profile()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var user = await _context.Users.FindAsync(userId);

            if (user == null)
                return NotFound();

            return View(user);
        }

        // Update customer profile
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profile(ApplicationUser model)
        {
            if (ModelState.IsValid)
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                var user = await _context.Users.FindAsync(userId);

                if (user != null)
                {
                    // Update allowed fields (if they exist in your ApplicationUser class)
                    user.PhoneNumber = model.PhoneNumber;

                    // Only update these if the properties exist in your ApplicationUser
                    // If you don't have these properties, remove these lines
                    if (model.GetType().GetProperty("FirstName") != null)
                        user.GetType().GetProperty("FirstName")?.SetValue(user, model.FirstName);

                    if (model.GetType().GetProperty("LastName") != null)
                        user.GetType().GetProperty("LastName")?.SetValue(user, model.LastName);

                    if (model.GetType().GetProperty("Address") != null)
                        user.GetType().GetProperty("Address")?.SetValue(user, model.Address);

                    if (model.GetType().GetProperty("City") != null)
                        user.GetType().GetProperty("City")?.SetValue(user, model.City);

                    if (model.GetType().GetProperty("PostalCode") != null)
                        user.GetType().GetProperty("PostalCode")?.SetValue(user, model.PostalCode);

                    await _context.SaveChangesAsync();
                    TempData["SuccessMessage"] = "Profile updated successfully!";
                    return RedirectToAction(nameof(Profile));
                }
            }

            return View(model);
        }

        // Helper method to calculate delivery progress
        private int CalculateDeliveryProgress(Order order)
        {
            if (order.CourierStatus == "Delivered") return 100;
            if (order.CourierStatus == "Shipped") return 75;
            if (order.CourierStatus == "Processing") return 50;
            if (order.CourierStatus == "Assigned") return 25;
            return 0;
        }

        // Helper method to get tracking timeline
        private List<TrackingEvent> GetTrackingTimeline(Order order)
        {
            var timeline = new List<TrackingEvent>();

            // Order placed
            timeline.Add(new TrackingEvent
            {
                Event = "Order Placed",
                Date = order.OrderDate?.ToString("dd MMM yyyy HH:mm"),
                Description = "Your order has been received",
                IsCompleted = true
            });

            // Payment confirmed
            if (order.PaymentStatus == "Paid")
            {
                timeline.Add(new TrackingEvent
                {
                    Event = "Payment Confirmed",
                    Date = order.OrderDate?.AddMinutes(5).ToString("dd MMM yyyy HH:mm"),
                    Description = "Payment has been processed successfully",
                    IsCompleted = true
                });
            }

            // Processing
            timeline.Add(new TrackingEvent
            {
                Event = "Processing",
                Date = order.OrderDate?.AddHours(1).ToString("dd MMM yyyy HH:mm"),
                Description = "Preparing your order for shipment",
                IsCompleted = order.CourierStatus == "Processing" || order.CourierStatus == "Shipped" || order.CourierStatus == "Delivered"
            });

            // Shipped
            timeline.Add(new TrackingEvent
            {
                Event = "Shipped",
                Date = order.ShippedDate?.ToString("dd MMM yyyy HH:mm"),
                Description = $"Order shipped via {order.CourierName}",
                IsCompleted = order.CourierStatus == "Shipped" || order.CourierStatus == "Delivered"
            });

            // Out for delivery
            if (order.CourierStatus == "Shipped" || order.CourierStatus == "Delivered")
            {
                timeline.Add(new TrackingEvent
                {
                    Event = "Out for Delivery",
                    Date = order.EstimatedDeliveryDate?.AddHours(-2).ToString("dd MMM yyyy HH:mm"),
                    Description = "Your order is out for delivery",
                    IsCompleted = order.CourierStatus == "Delivered"
                });
            }

            // Delivered
#pragma warning disable CS8601 // Possible null reference assignment.
            timeline.Add(new TrackingEvent
            {
                Event = "Delivered",
                Date = order.DeliveredDate?.ToString("dd MMM yyyy HH:mm"),
                Description = "Order has been delivered",
                IsCompleted = order.CourierStatus == "Delivered"
            });
#pragma warning restore CS8601 // Possible null reference assignment.

            return timeline;
        }
    }

    // Tracking event model for timeline
    public class TrackingEvent
    {
        public string? Event { get; set; }
        public string? Date { get; set; }
        public string? Description { get; set; }
        public bool IsCompleted { get; set; }
    }
}