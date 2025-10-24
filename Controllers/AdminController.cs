using Eleganzeblend_byNozzy.Data;
using Eleganzeblend_byNozzy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Mail;
using System.Security.Claims;

namespace African_Beauty_Trading.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        public AdminController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager)
        {
            _context = context;
            _userManager = userManager;
            _roleManager = roleManager;
        }

        // Dashboard home
        public async Task<IActionResult> Dashboard()
        {
            ViewBag.NavActive = "Dashboard";

            // KPIs
            var paidCount = await _context.Orders.CountAsync(o => o.PaymentStatus == "Paid");
            var pendingCount = await _context.Orders.CountAsync(o => o.PaymentStatus == "Pending");
            var cancelledCount = await _context.Orders.CountAsync(o => o.PaymentStatus == "Cancelled");
            var totalCount = await _context.Orders.CountAsync();
            var totalRevenue = await _context.Orders
                .Where(o => o.PaymentStatus == "Paid")
                .SumAsync(o => (decimal?)o.TotalPrice) ?? 0m;

            ViewBag.PaidOrders = paidCount;
            ViewBag.PendingOrders = pendingCount;
            ViewBag.CancelledOrders = cancelledCount;
            ViewBag.TotalOrders = totalCount;
            ViewBag.TotalRevenue = totalRevenue;

            // Last 7 days: counts for Paid vs Pending - FIXED for nullable DateTime
            var start = DateTime.Today.AddDays(-6);
            var last7 = await _context.Orders
                .Where(o => o.OrderDate.HasValue && o.OrderDate >= start)
                .ToListAsync();

            var groupedLast7 = last7
                .GroupBy(o => o.OrderDate.Value.Date)
                .ToDictionary(g => g.Key, g => new {
                    Paid = g.Count(x => x.PaymentStatus == "Paid"),
                    Pending = g.Count(x => x.PaymentStatus == "Pending")
                });

            var labels = Enumerable.Range(0, 7).Select(i => start.AddDays(i)).ToList();
            var paidSeries = labels.Select(d => groupedLast7.ContainsKey(d) ? groupedLast7[d].Paid : 0).ToList();
            var pendingSeries = labels.Select(d => groupedLast7.ContainsKey(d) ? groupedLast7[d].Pending : 0).ToList();

            ViewBag.ChartLabels = labels.Select(d => d.ToString("dd MMM")).ToArray();
            ViewBag.ChartPaid = paidSeries.ToArray();
            ViewBag.ChartPending = pendingSeries.ToArray();

            // Recent Orders (top 8)
            var recent = await _context.Orders
                .Include(o => o.Customer)
                .OrderByDescending(o => o.OrderDate)
                .Take(8)
                .ToListAsync();

            // Latest Notifications (top 10)
            var notifications = await _context.AdminNotifications
                .OrderByDescending(n => n.CreatedDate)
                .Take(10)
                .ToListAsync();

            ViewBag.Notifications = notifications;

            return View(recent);
        }

        // List all orders
        public async Task<IActionResult> Orders(string status)
        {
            var orders = _context.Orders
                .Include(o => o.Customer)
                .Include(o => o.OrderItems)
                .AsQueryable();

            if (!string.IsNullOrEmpty(status))
            {
                orders = orders.Where(o => o.PaymentStatus == status);
            }

            return View(await orders.ToListAsync());
        }

        // View order details
        public async Task<IActionResult> OrderDetails(int id)
        {
            var order = await _context.Orders
                .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Product)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null) return NotFound();

            return View(order);
        }

        // GET: Assign Courier
        public async Task<IActionResult> AssignCourier(int id)
        {
            var order = await _context.Orders
                .Include(o => o.Customer)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null) return NotFound();

            // Courier options
            var couriers = new List<SelectListItem>
            {
                new SelectListItem { Value = "PEP", Text = "PEP Courier" },
                new SelectListItem { Value = "Other", Text = "Other Courier" }
            };

            ViewBag.CourierName = new SelectList(couriers, "Value", "Text");

            return View(order);
        }

        // POST: Save courier assignment
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignCourier(int orderId, string courierName, string trackingNumber, DateTime? estimatedDelivery)
        {
            if (string.IsNullOrWhiteSpace(courierName))
            {
                TempData["Error"] = "Please select a courier.";
                return RedirectToAction(nameof(AssignCourier), new { id = orderId });
            }

            var order = await _context.Orders
                .Include(o => o.Customer)
                .FirstOrDefaultAsync(o => o.Id == orderId);

            if (order == null) return NotFound();

            // Update order with courier assignment
            order.CourierName = courierName;
            order.CourierStatus = "Assigned";
            order.CourierTrackingNumber = trackingNumber;
            order.EstimatedDeliveryDate = estimatedDelivery ?? DateTime.Now.AddDays(3);
            order.ShippedDate = DateTime.Now;
            order.Priority = "Normal";

            await _context.SaveChangesAsync();

            TempData["Message"] = $"Courier assigned successfully! Tracking Number: {trackingNumber}";

            return RedirectToAction(nameof(OrderDetails), new { id = orderId });
        }

        public async Task<bool> TestStudentEmail()
        {
            try
            {
                using (var message = new MailMessage())
                {
                    message.From = new MailAddress("22246252@dut4life.ac.za", "African Beauty Trading");
                    message.To.Add("22221164@dut4life.ac.za");
                    message.Subject = "Test from DUT4Life Account";
                    message.Body = "This is a test email from your DUT student account.";

                    using (var smtpClient = new SmtpClient("mail.dut.ac.za", 587))
                    {
                        smtpClient.Credentials = new NetworkCredential(
                            "22246252@dut4life.ac.za",
                            "$$Dut010929"
                        );
                        smtpClient.EnableSsl = true;
                        smtpClient.DeliveryMethod = SmtpDeliveryMethod.Network;
                        smtpClient.UseDefaultCredentials = false;
                        smtpClient.Timeout = 20000;

                        await smtpClient.SendMailAsync(message);
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError($"DUT Email Test failed: {ex.Message}");
                System.Diagnostics.Trace.TraceError($"Stack Trace: {ex.StackTrace}");
                return false;
            }
        }

        [HttpPost]
        public async Task<JsonResult> MarkNotificationAsRead(int id)
        {
            var note = await _context.AdminNotifications.FindAsync(id);
            if (note != null)
            {
                note.IsRead = true;
                note.ReadDate = DateTime.Now;
                await _context.SaveChangesAsync();
                return Json(new { success = true });
            }
            return Json(new { success = false });
        }

        [HttpPost]
        public async Task<JsonResult> MarkAllNotificationsAsRead()
        {
            var notes = await _context.AdminNotifications.Where(n => !n.IsRead).ToListAsync();
            foreach (var n in notes)
            {
                n.IsRead = true;
                n.ReadDate = DateTime.Now;
            }
            await _context.SaveChangesAsync();
            return Json(new { success = true, count = notes.Count });
        }

        // GET: Create Order
        public async Task<IActionResult> CreateOrder()
        {
            ViewBag.NavActive = "Orders";

            // Get all customers
            var customers = await _userManager.GetUsersInRoleAsync("Customer");
            ViewBag.CustomerId = new SelectList(customers, "Id", "Email");

            // Get all products
            var products = await _context.Products.Where(p => p.Stock > 0).ToListAsync();
            ViewBag.Products = products;

            return View();
        }

        // POST: Create Order
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateOrder(string customerId, List<OrderItemViewModel> orderItems, string Priority)
        {
            if (string.IsNullOrEmpty(customerId) || orderItems == null || !orderItems.Any())
            {
                TempData["Error"] = "Please select a customer and add at least one item.";
                return RedirectToAction(nameof(CreateOrder));
            }

            try
            {
                var customer = await _userManager.FindByIdAsync(customerId);
                if (customer == null)
                {
                    TempData["Error"] = "Customer not found.";
                    return RedirectToAction(nameof(CreateOrder));
                }

                // Create new order
                var order = new Order
                {
                    CustomerId = customerId,
                    OrderDate = DateTime.Now,
                    PaymentStatus = "Paid",
                    CourierName = "PEP",
                    CourierStatus = "Processing",
                    TotalPrice = 0,
                    OrderItems = new List<OrderItem>()
                };

                decimal totalPrice = 0;

                foreach (var item in orderItems.Where(i => i.Quantity > 0))
                {
                    var product = await _context.Products.FindAsync(item.ProductId);
                    if (product == null || product.Stock < item.Quantity)
                    {
                        TempData["Error"] = $"Insufficient stock for {product?.Name ?? "unknown product"}.";
                        return RedirectToAction(nameof(CreateOrder));
                    }

                    var orderItem = new OrderItem
                    {
                        ProductId = item.ProductId,
                        Quantity = item.Quantity,
                        Price = product.Price * item.Quantity
                    };

                    totalPrice += orderItem.Price;
                    order.OrderItems.Add(orderItem);

                    // Reduce stock
                    product.Stock -= item.Quantity;
                }

                order.TotalPrice = totalPrice;
                order.Priority = !string.IsNullOrEmpty(Priority) ? Priority : "Normal";

                // Save order first to generate ID
                _context.Orders.Add(order);
                await _context.SaveChangesAsync();

                // Now generate tracking number with actual ID
                order.CourierTrackingNumber = "PEP" + order.Id.ToString().PadLeft(8, '0');
                await _context.SaveChangesAsync();

                TempData["Message"] = "Order created successfully!";
                return RedirectToAction(nameof(OrderDetails), new { id = order.Id });
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Error creating order: " + ex.Message;
                return RedirectToAction(nameof(CreateOrder));
            }
        }

        // Helper method to get product details for AJAX
        [HttpGet]
        public async Task<JsonResult> GetProductDetails(int productId)
        {
            var product = await _context.Products.FindAsync(productId);
            if (product == null)
            {
                return Json(new { success = false });
            }

            return Json(new
            {
                success = true,
                name = product.Name,
                price = product.Price,
                stock = product.Stock
            });
        }

        // POST: Update Courier Status
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateCourierStatus(int orderId, string courierStatus, string trackingNumber, DateTime? estimatedDelivery)
        {
            var order = await _context.Orders.FindAsync(orderId);

            if (order == null)
            {
                return NotFound();
            }

            order.CourierStatus = courierStatus;

            if (!string.IsNullOrEmpty(trackingNumber))
            {
                order.CourierTrackingNumber = trackingNumber;
            }

            if (estimatedDelivery.HasValue)
            {
                order.EstimatedDeliveryDate = estimatedDelivery;
            }

            // Update shipping date if status changed to Shipped
            if (courierStatus == "Shipped" && !order.ShippedDate.HasValue)
            {
                order.ShippedDate = DateTime.Now;
            }

            // Update delivery date if status changed to Delivered
            if (courierStatus == "Delivered")
            {
                order.DeliveredDate = DateTime.Now;
            }

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Order status updated successfully.";
            return RedirectToAction(nameof(OrderDetails), new { id = orderId });
        }

        // View for managing courier assignments
        public async Task<IActionResult> ManageCouriers()
        {
            var orders = await _context.Orders
                .Include(o => o.Customer)
                .Where(o => o.PaymentStatus == "Paid" && o.CourierStatus != "Delivered")
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            return View(orders);
        }

        // Quick assign PEP courier
        [HttpPost]
        public async Task<JsonResult> QuickAssignPep(int orderId)
        {
            var order = await _context.Orders.FindAsync(orderId);
            if (order == null)
            {
                return Json(new { success = false, message = "Order not found" });
            }

            try
            {
                order.CourierName = "PEP";
                order.CourierStatus = "Assigned";
                order.CourierTrackingNumber = "PEP" + order.Id.ToString().PadLeft(8, '0');
                order.EstimatedDeliveryDate = DateTime.Now.AddDays(3);
                order.ShippedDate = DateTime.Now;

                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "PEP Courier assigned successfully", trackingNumber = order.CourierTrackingNumber });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error assigning courier: " + ex.Message });
            }
        }

        // Bulk update courier status
        [HttpPost]
        public async Task<JsonResult> BulkUpdateCourierStatus(int[] orderIds, string courierStatus)
        {
            if (orderIds == null || !orderIds.Any())
            {
                return Json(new { success = false, message = "No orders selected." });
            }

            try
            {
                var orders = await _context.Orders.Where(o => orderIds.Contains(o.Id)).ToListAsync();
                foreach (var order in orders)
                {
                    order.CourierStatus = courierStatus;

                    if (courierStatus == "Shipped" && !order.ShippedDate.HasValue)
                    {
                        order.ShippedDate = DateTime.Now;
                    }

                    if (courierStatus == "Delivered")
                    {
                        order.DeliveredDate = DateTime.Now;
                    }
                }

                await _context.SaveChangesAsync();

                return Json(new { success = true, message = $"Updated {orders.Count} orders to {courierStatus} status." });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error updating orders: " + ex.Message });
            }
        }

        // Order statistics for reporting
        public async Task<IActionResult> OrderStatistics()
        {
            ViewBag.NavActive = "Statistics";

            // Monthly revenue - handle nullable OrderDate
            var monthlyRevenue = await _context.Orders
                .Where(o => o.PaymentStatus == "Paid" && o.OrderDate.HasValue)
                .ToListAsync();

            var monthlyRevenueGrouped = monthlyRevenue
                .GroupBy(o => new { Year = o.OrderDate.Value.Year, Month = o.OrderDate.Value.Month })
                .Select(g => new
                {
                    Period = new DateTime(g.Key.Year, g.Key.Month, 1),
                    Revenue = g.Sum(o => o.TotalPrice),
                    Orders = g.Count()
                })
                .OrderBy(x => x.Period)
                .ToList();

            ViewBag.MonthlyRevenue = monthlyRevenueGrouped;

            // Top products
            var topProducts = await _context.OrderItems
                .GroupBy(oi => oi.ProductId)
                .Select(g => new
                {
                    ProductId = g.Key,
                    TotalSold = g.Sum(oi => oi.Quantity),
                    ProductName = _context.Products.First(p => p.Id == g.Key).Name
                })
                .OrderByDescending(x => x.TotalSold)
                .Take(10)
                .ToListAsync();

            ViewBag.TopProducts = topProducts;

            return View();
        }
    }

    public class OrderItemViewModel
    {
        public int ProductId { get; set; }
        public int Quantity { get; set; }
    }
}