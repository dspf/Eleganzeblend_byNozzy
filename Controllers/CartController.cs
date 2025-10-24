using Eleganzeblend_byNozzy.Data;
using Eleganzeblend_byNozzy.Models;
using Eleganzeblend_byNozzy.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Security.Claims;
using System.Text;

namespace African_Beauty_Trading.Controllers
{
    [Authorize(Roles = "Customer")]
    public class CartController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public CartController(ApplicationDbContext context, IHttpContextAccessor httpContextAccessor)
        {
            _context = context;
            _httpContextAccessor = httpContextAccessor;
        }

        // View Cart
        public IActionResult Index()
        {
            var cart = HttpContext.Session.GetObject<List<CartItem>>("Cart") ?? new List<CartItem>();
            return View(cart);
        }

        // POST: Cart/UpdateCart with Stock Validation
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateCart(List<CartQuantityUpdate> quantities, string actionType)
        {
            try
            {
                var cart = HttpContext.Session.GetObject<List<CartItem>>("Cart") ?? new List<CartItem>();
                var stockErrors = new List<string>();

                if (quantities != null && quantities.Any())
                {
                    foreach (var quantityUpdate in quantities)
                    {
                        var cartItem = cart.FirstOrDefault(item =>
                            item.ProductId == quantityUpdate.ProductId);

                        if (cartItem != null)
                        {
                            // Get current product stock
                            var product = await _context.Products.FindAsync(quantityUpdate.ProductId);
                            if (product == null)
                            {
                                stockErrors.Add($"Product {cartItem.ProductName} not found.");
                                continue;
                            }

                            // Validate requested quantity against available stock
                            int requestedQuantity = Math.Max(1, quantityUpdate.Quantity);

                            if (requestedQuantity > product.Stock)
                            {
                                // Set to maximum available stock
                                cartItem.Quantity = Math.Max(1, product.Stock);
                                stockErrors.Add($"Only {product.Stock} units of {cartItem.ProductName} are available. Quantity adjusted.");
                            }
                            else
                            {
                                cartItem.Quantity = requestedQuantity;
                            }
                        }
                    }

                    // Save updated cart back to session
                    HttpContext.Session.SetObject("Cart", cart);

                    if (stockErrors.Any())
                    {
                        TempData["WarningMessage"] = string.Join(" ", stockErrors);
                    }
                    else
                    {
                        TempData["SuccessMessage"] = "Cart updated successfully!";
                    }
                }

                // Redirect based on action type
                if (actionType == "continue")
                {
                    return RedirectToAction("Browse", "Customer");
                }

                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = "Error updating cart: " + ex.Message;
                return RedirectToAction(nameof(Index));
            }
        }

        // ViewModel for quantity updates
        public class CartQuantityUpdate
        {
            public int ProductId { get; set; }
            public int Quantity { get; set; }
        }

        // Add to Cart with Stock Validation
        [HttpPost]
        public async Task<IActionResult> AddToCart(int productId, int quantity = 1)
        {
            var product = await _context.Products.FindAsync(productId);
            if (product == null)
            {
                TempData["ErrorMessage"] = "Product not found";
                return RedirectToAction(nameof(Index));
            }

            // Check if product has sufficient stock
            if (product.Stock <= 0)
            {
                TempData["ErrorMessage"] = "Product is out of stock";
                return RedirectToAction(nameof(Index));
            }

            var cart = HttpContext.Session.GetObject<List<CartItem>>("Cart") ?? new List<CartItem>();

            // Calculate total quantity that would be in cart after adding
            var existing = cart.FirstOrDefault(c => c.ProductId == productId);
            int totalQuantityInCart = existing?.Quantity ?? 0;
            int requestedTotalQuantity = totalQuantityInCart + quantity;

            // Validate against available stock
            if (requestedTotalQuantity > product.Stock)
            {
                int availableToAdd = product.Stock - totalQuantityInCart;
                if (availableToAdd <= 0)
                {
                    TempData["ErrorMessage"] = "Cannot add more items. Stock limit reached.";
                    return RedirectToAction(nameof(Index));
                }
                TempData["ErrorMessage"] = $"Only {availableToAdd} more items can be added to cart.";
                return RedirectToAction(nameof(Index));
            }

            // Add or update cart item
            if (existing != null)
            {
                existing.Quantity += quantity;
            }
            else
            {
                cart.Add(new CartItem
                {
                    ProductId = product.Id,
                    ProductName = product.Name,
                    Price = product.Price,
                    Quantity = quantity
                });
            }

            HttpContext.Session.SetObject("Cart", cart);
            TempData["SuccessMessage"] = "Item added to cart successfully!";
            return RedirectToAction(nameof(Index));
        }

        // Remove from Cart
        public IActionResult RemoveFromCart(int productId)
        {
            var cart = HttpContext.Session.GetObject<List<CartItem>>("Cart");
            if (cart != null)
            {
                var item = cart.FirstOrDefault(c => c.ProductId == productId);
                if (item != null)
                    cart.Remove(item);

                HttpContext.Session.SetObject("Cart", cart);
            }
            return RedirectToAction(nameof(Index));
        }

        // Checkout
        // GET: Checkout
        public IActionResult Checkout()
        {
            var cart = HttpContext.Session.GetObject<List<CartItem>>("Cart");
            if (cart == null || !cart.Any())
                return RedirectToAction(nameof(Index));

            return View();
        }

        // POST: Checkout with Stock Validation
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(string address, string city, string postalCode, string phone, string notes)
        {
            try
            {
                var cart = HttpContext.Session.GetObject<List<CartItem>>("Cart") ?? new List<CartItem>();
                if (!cart.Any())
                {
                    TempData["ErrorMessage"] = "Your cart is empty.";
                    return RedirectToAction(nameof(Index));
                }

                // Create new order
                var order = new Order
                {
                    CustomerId = User.FindFirstValue(ClaimTypes.NameIdentifier),
                    OrderDate = DateTime.Now,
                    DeliveryAddress = $"{address}, {city}, {postalCode}",
                    PaymentStatus = "Pending",
                    CourierName = "PEP",
                    CourierStatus = "Awaiting Payment",
                    Priority = "Normal",
                    OrderItems = new List<OrderItem>()
                };

                decimal totalAmount = 0;

                System.Diagnostics.Trace.TraceInformation($"=== CART ANALYSIS START ===");
                System.Diagnostics.Trace.TraceInformation($"Cart has {cart.Count} items");

                foreach (var c in cart)
                {
                    System.Diagnostics.Trace.TraceInformation($"Processing: {c.ProductName}, Qty: {c.Quantity}");

                    // ✅ CALCULATE AMOUNT (NO DIVISION)
                    decimal itemTotal = c.Price * c.Quantity;

                    System.Diagnostics.Trace.TraceInformation($"PURCHASE - Price: {c.Price}, Qty: {c.Quantity}, Total: {itemTotal}");

                    totalAmount += itemTotal;
                    System.Diagnostics.Trace.TraceInformation($"Subtotal after purchase: {totalAmount}");

                    // Store in database (NO DIVISION)
                    order.OrderItems.Add(new OrderItem
                    {
                        ProductId = c.ProductId,
                        Quantity = c.Quantity,
                        Price = itemTotal, // NO DIVISION
                    });
                }

                System.Diagnostics.Trace.TraceInformation($"=== FINAL TOTAL: {totalAmount} ===");

                // ✅ CRITICAL FIX: NO DIVISION - Send the amount as is to PayFast
                decimal finalAmount = totalAmount; // NO DIVISION BY 100
                // ✅ Ensure consistent rounding to 2 decimals (away from zero)
                decimal roundedAmount = Math.Round(finalAmount, 2, MidpointRounding.AwayFromZero);
                System.Diagnostics.Trace.TraceInformation($"1. Calculated Final Amount: {finalAmount}");

                order.TotalPrice = roundedAmount;
                System.Diagnostics.Trace.TraceInformation($"2. Assigned to order.TotalPrice: {order.TotalPrice}");

                // SAVE THE ORDER AND REDUCE STOCK IN TRANSACTION
                using (var transaction = await _context.Database.BeginTransactionAsync())
                {
                    try
                    {
                        _context.Orders.Add(order);
                        await _context.SaveChangesAsync();
                        System.Diagnostics.Trace.TraceInformation($"Order {order.Id} saved with TotalPrice: {order.TotalPrice}");

                        // ✅ CRITICAL: Reduce stock for all items in a single transaction
                        foreach (var cartItem in cart)
                        {
                            var product = await _context.Products.FindAsync(cartItem.ProductId);
                            if (product != null)
                            {
                                // Final stock validation (in case of concurrent orders)
                                if (product.Stock >= cartItem.Quantity)
                                {
                                    product.Stock -= cartItem.Quantity;
                                    System.Diagnostics.Trace.TraceInformation($"Reduced stock for Product {cartItem.ProductId} by {cartItem.Quantity}. New stock: {product.Stock}");
                                }
                                else
                                {
                                    // This should not happen due to earlier validation, but handle gracefully
                                    await transaction.RollbackAsync();
                                    TempData["ErrorMessage"] = $"Insufficient stock for {product.Name}. Please update your cart.";
                                    return RedirectToAction(nameof(Index));
                                }
                            }
                        }

                        await _context.SaveChangesAsync();
                        await transaction.CommitAsync();
                        System.Diagnostics.Trace.TraceInformation("Stock reduction completed successfully");
                    }
                    catch (Exception ex)
                    {
                        await transaction.RollbackAsync();
                        System.Diagnostics.Trace.TraceError($"Transaction failed: {ex.Message}");
                        TempData["ErrorMessage"] = "Order processing failed. Please try again.";
                        return RedirectToAction(nameof(Index));
                    }
                }

                // 🔗 PayFast redirect - Send the amount WITHOUT DIVISION
                string baseUrl = $"{Request.Scheme}://{Request.Host}";
                var payfast = new PayFastService(baseUrl);

                System.Diagnostics.Trace.TraceInformation($"Using amount for PayFast (rounded): {roundedAmount}");

                string paymentUrl = payfast.GeneratePaymentUrl(
                    order.Id.ToString(),
                    "African Heritage Order",
                    roundedAmount // NO DIVISION - Send 800.00 for R800.00, rounded to 2 decimals
                );

                System.Diagnostics.Trace.TraceInformation($"Redirecting to PayFast with URL: {paymentUrl}");
                return Redirect(paymentUrl);
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = "Checkout error: " + ex.Message;
                return RedirectToAction(nameof(Index));
            }
        }

        // After successful payment
        [AllowAnonymous]
        public async Task<IActionResult> PaymentSuccess(string m_payment_id)
        {
            System.Diagnostics.Trace.TraceInformation($"=== PAYMENT SUCCESS CALLED ===");
            System.Diagnostics.Trace.TraceInformation($"m_payment_id: {m_payment_id}");

            // Also check for other possible parameter names
            string orderId = m_payment_id ?? Request.Query["orderId"].ToString() ?? Request.Query["pf_payment_id"].ToString();

            if (string.IsNullOrEmpty(orderId))
            {
                ViewBag.Message = "Invalid order reference. Please contact support with your payment details.";
                return View();
            }

            var order = await _context.Orders.FindAsync(int.Parse(orderId));
            if (order != null)
            {
                System.Diagnostics.Trace.TraceInformation($"Found Order {order.Id}, Current Status: {order.PaymentStatus}");

                // CRITICAL: Update payment status immediately regardless of current status
                if (order.PaymentStatus != "Paid")
                {
                    System.Diagnostics.Trace.TraceInformation($"Updating Order {order.Id} from {order.PaymentStatus} to PAID");

                    order.PaymentStatus = "Paid";
                    order.CourierStatus = "Processing";
                    order.EstimatedDeliveryDate = DateTime.Now.AddDays(3);
                    order.ShippedDate = DateTime.Now.AddDays(1);
                    order.CourierTrackingNumber = "PEP" + order.Id.ToString().PadLeft(8, '0');

                    await _context.SaveChangesAsync();
                    System.Diagnostics.Trace.TraceInformation($"✅ PAYMENT SUCCESS: Order {order.Id} marked as PAID");
                }
                else
                {
                    System.Diagnostics.Trace.TraceInformation($"Order {order.Id} is already Paid");
                }

                // Clear cart
                HttpContext.Session.Remove("Cart");
                HttpContext.Session.Remove("OrderId");

                ViewBag.Message = "Payment completed successfully! Your order is being processed.";
                ViewBag.OrderNumber = order.Id;
                ViewBag.TrackingNumber = order.CourierTrackingNumber;
            }
            else
            {
                System.Diagnostics.Trace.TraceError($"❌ Order {orderId} not found in database");
                ViewBag.Message = "Order not found. Please contact support with your payment reference.";
            }

            return View();
        }

        // If user cancels
        [AllowAnonymous]
        public async Task<IActionResult> PaymentCancel(string orderId)
        {
            if (!string.IsNullOrEmpty(orderId))
            {
                int id = int.Parse(orderId);
                var order = await _context.Orders.FindAsync(id);

                if (order != null)
                {
                    order.PaymentStatus = "Cancelled"; // Mark as cancelled
                    await _context.SaveChangesAsync();
                }
            }

            TempData["ErrorMessage"] = "Payment was cancelled.";
            return RedirectToAction(nameof(Index));
        }

        // PayFast server-to-server notification (IPN) - FIXED VERSION
        [HttpPost]
        [AllowAnonymous]
        public async Task<IActionResult> PaymentNotify()
        {
            System.Diagnostics.Trace.TraceInformation("=== 🚀 PAYFAST IPN STARTED ===");

            try
            {
                // Log all incoming data
                System.Diagnostics.Trace.TraceInformation("=== 📦 INCOMING IPN DATA ===");
                var formData = await Request.ReadFormAsync();
                foreach (string key in formData.Keys)
                {
                    System.Diagnostics.Trace.TraceInformation("  " + key + ": " + formData[key]);
                }

                // Validate signature
                string merchantPassphrase = null; // Set this if you have a passphrase
                bool isValid = ValidatePayFastSignature(formData, merchantPassphrase);

                if (!isValid)
                {
                    System.Diagnostics.Trace.TraceError("❌ IPN SIGNATURE VALIDATION FAILED");
                    return BadRequest();
                }

                // Extract data
                string orderId = formData["m_payment_id"];
                string paymentStatus = formData["payment_status"];
                string pfPaymentId = formData["pf_payment_id"];
                string amountGross = formData["amount_gross"];

                System.Diagnostics.Trace.TraceInformation("📋 IPN DATA - Order: " + orderId + ", Status: " + paymentStatus + ", PF ID: " + pfPaymentId + ", Amount: " + amountGross);

                if (string.IsNullOrEmpty(orderId))
                {
                    System.Diagnostics.Trace.TraceError("❌ IPN: No order ID received");
                    return BadRequest();
                }

                // Find and update order
                var order = await _context.Orders.FindAsync(int.Parse(orderId));
                if (order == null)
                {
                    System.Diagnostics.Trace.TraceError("❌ IPN: Order " + orderId + " not found in database");
                    return Ok();
                }

                System.Diagnostics.Trace.TraceInformation("📊 ORDER FOUND - ID: " + order.Id + ", Current Status: " + order.PaymentStatus + ", Total: " + order.TotalPrice);

                // Process payment
                if (paymentStatus == "COMPLETE")
                {
                    // Verify amount
                    decimal paidAmount = decimal.Parse(amountGross, CultureInfo.InvariantCulture);
                    if (paidAmount == order.TotalPrice)
                    {
                        order.PaymentStatus = "Paid";
                        order.CourierStatus = "Processing";
                        order.EstimatedDeliveryDate = DateTime.Now.AddDays(3);
                        order.ShippedDate = DateTime.Now.AddDays(1);
                        order.CourierTrackingNumber = "PEP" + order.Id.ToString().PadLeft(8, '0');

                        await _context.SaveChangesAsync();

                        HttpContext.Session.Remove("Cart");
                        HttpContext.Session.Remove("OrderId");

                        System.Diagnostics.Trace.TraceInformation($"✅ IPN SUCCESS: Order {orderId} marked as PAID");

                        // Send email notification (optional)
                        await SendPaymentConfirmation(order);
                    }
                    else
                    {
                        System.Diagnostics.Trace.TraceError("💰 AMOUNT MISMATCH: Paid " + paidAmount + ", Expected " + order.TotalPrice);
                    }
                }
                else
                {
                    order.PaymentStatus = paymentStatus;
                    await _context.SaveChangesAsync();
                    System.Diagnostics.Trace.TraceInformation("ℹ️ IPN: Order " + order.Id + " status: " + paymentStatus);
                }

                System.Diagnostics.Trace.TraceInformation("=== ✅ PAYFAST IPN COMPLETED ===");
                return Ok();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("💥 IPN ERROR: " + ex.Message);
                System.Diagnostics.Trace.TraceError("Stack Trace: " + ex.StackTrace);
                return StatusCode(500);
            }
        }

        private async Task SendPaymentConfirmation(Order order)
        {
            try
            {
                // Implement email sending logic here
                System.Diagnostics.Trace.TraceInformation("Payment confirmation email would be sent for Order " + order.Id);
                await Task.CompletedTask;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Email sending failed: " + ex.Message);
            }
        }

        // ✅ MANUAL SIGNATURE VALIDATION METHOD (Follows PayFast's official process)
        private bool ValidatePayFastSignature(IFormCollection data, string passphrase)
        {
            // Get the signature sent by PayFast
            string signatureSent = data["signature"];
            if (string.IsNullOrEmpty(signatureSent))
            {
                return false;
            }

            // Remove the 'signature' field from the data for validation
            var filteredData = data.Where(k => k.Key != "signature")
                                 .OrderBy(k => k.Key)
                                 .ToDictionary(k => k.Key, k => k.Value.ToString());

            StringBuilder builder = new StringBuilder();

            // Concatenate the parameters in alphabetical order
            foreach (var key in filteredData.Keys.OrderBy(k => k))
            {
                builder.Append($"{key}={Uri.EscapeDataString(filteredData[key])}&");
            }

            // Add the passphrase if it exists
            string payload = builder.ToString().TrimEnd('&');
            if (!string.IsNullOrEmpty(passphrase))
            {
                payload += $"&passphrase={Uri.EscapeDataString(passphrase)}";
            }

            // Create the MD5 hash
            using (var md5 = System.Security.Cryptography.MD5.Create())
            {
                byte[] hashBytes = md5.ComputeHash(Encoding.UTF8.GetBytes(payload));
                string computedSignature = BitConverter.ToString(hashBytes).Replace("-", "").ToLower();

                // Compare the computed signature with the one sent by PayFast
                return computedSignature == signatureSent;
            }
        }

        public async Task<IActionResult> OrderConfirmation(int id)
        {
            var order = await _context.Orders.FindAsync(id);
            return View(order);
        }
    }

    // Session extension methods for ASP.NET Core
    public static class SessionExtensions
    {
        public static void SetObject<T>(this ISession session, string key, T value)
        {
            session.SetString(key, System.Text.Json.JsonSerializer.Serialize(value));
        }

        public static T GetObject<T>(this ISession session, string key)
        {
            var value = session.GetString(key);
            return value == null ? default(T) : System.Text.Json.JsonSerializer.Deserialize<T>(value);
        }
    }
}