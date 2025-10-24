using Eleganzeblend_byNozzy.Data;
using Eleganzeblend_byNozzy.Hubs;
using Eleganzeblend_byNozzy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Security.Claims;

namespace Eleganzeblend_byNozzy.Controllers
{
    [Authorize]
    public class CustomerChatController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IHubContext<ChatHub> _hubContext;

        public CustomerChatController(ApplicationDbContext context, IHubContext<ChatHub> hubContext)
        {
            _context = context;
            _hubContext = hubContext;
        }

        public async Task<IActionResult> Index()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var userName = User.Identity.Name;

            // Check if user exists in AspNetUsers table
            var userExists = await _context.Users.AnyAsync(u => u.Id == userId);
            if (!userExists)
            {
                TempData["ErrorMessage"] = "User account not found. Please log in again.";
                return RedirectToAction("Login", "Account");
            }

            var chatRoom = await _context.ChatRooms
                .Include(c => c.Admin)
                .Include(c => c.Messages)
                .FirstOrDefaultAsync(c => c.CustomerId == userId && c.IsActive);

            if (chatRoom == null)
            {
                // Create new chat room if none exists
                chatRoom = new ChatRoom
                {
                    CustomerId = userId,
                    CustomerName = userName,
                    CreatedAt = DateTime.Now,
                    LastActivity = DateTime.Now,
                    IsActive = true
                };
                _context.ChatRooms.Add(chatRoom);
                await _context.SaveChangesAsync();
            }

            return View(chatRoom);
        }

        [HttpPost]
        public async Task<JsonResult> SendMessage(int roomId, string message)
        {
            try
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                var userName = User.Identity.Name;

                var chatMessage = new ChatMessage
                {
                    ChatRoomId = roomId,
                    SenderId = userId,
                    SenderName = userName,
                    Message = message,
                    SentAt = DateTime.Now,
                    IsRead = false
                };

                await _context.ChatMessages.AddAsync(chatMessage);

                var room = await _context.ChatRooms.FindAsync(roomId);
                if (room != null)
                {
                    room.LastActivity = DateTime.Now;
                    await _context.SaveChangesAsync();

                    // Send real-time message via SignalR
                    var timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm");

                    // Send to the specific chat room
                    await _hubContext.Clients.Group(roomId.ToString())
                        .SendAsync("receiveMessage", userName, message, timestamp);

                    // Send to all admins
                    await _hubContext.Clients.Group("Admins")
                        .SendAsync("receiveMessage", "Customer: " + userName, message, timestamp);

                    return Json(new { success = true });
                }

                return Json(new { success = false, error = "Chat room not found" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetMessages(int roomId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var messages = await _context.ChatMessages
                .Where(m => m.ChatRoomId == roomId)
                .OrderBy(m => m.SentAt)
                .Select(m => new {
                    sender = m.SenderName,
                    message = m.Message,
                    time = m.SentAt.ToString("yyyy-MM-dd HH:mm"),
                    isMe = m.SenderId == userId
                })
                .ToListAsync();

            return Json(messages);
        }

        [HttpGet]
        public async Task<JsonResult> GetUnreadCount()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var unreadCount = await _context.ChatRooms
                .Where(cr => cr.CustomerId == userId && cr.IsActive)
                .SelectMany(cr => cr.Messages)
                .CountAsync(m => !m.IsRead && m.SenderId != userId);

            return Json(new { unreadCount = unreadCount });
        }
    }
}