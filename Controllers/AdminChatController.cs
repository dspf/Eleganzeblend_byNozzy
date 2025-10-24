using Microsoft.AspNetCore.Mvc;

namespace Eleganzeblend_byNozzy.Controllers
{
    using global::Eleganzeblend_byNozzy.Data;
    using global::Eleganzeblend_byNozzy.Models;
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.EntityFrameworkCore;
    using System.Security.Claims;

    namespace Eleganzeblend_byNozzy.Controllers
    {
        [Authorize(Roles = "Admin")]
        public class AdminChatController : Controller
        {
            private readonly ApplicationDbContext _context;

            public AdminChatController(ApplicationDbContext context)
            {
                _context = context;
            }

            // GET: Show all active chat rooms for admin
            public async Task<IActionResult> Index()
            {
                try
                {
                    var activeChatRooms = await _context.ChatRooms
                        .Include(cr => cr.Messages)
                        .Where(cr => cr.IsActive)
                        .OrderByDescending(cr => cr.LastActivity)
                        .ToListAsync();

                    ViewBag.ActiveChatCount = activeChatRooms.Count;
                    return View(activeChatRooms);
                }
                catch (Exception ex)
                {
                    TempData["ErrorMessage"] = $"Error loading chats: {ex.Message}";
                    return View(new List<ChatRoom>());
                }
            }

            // GET: Show specific chat room for admin
            public async Task<IActionResult> ChatRoom(int id)
            {
                try
                {
                    var chatRoom = await _context.ChatRooms
                        .Include(cr => cr.Messages)
                        .FirstOrDefaultAsync(cr => cr.Id == id);

                    if (chatRoom == null)
                    {
                        TempData["ErrorMessage"] = "Chat room not found.";
                        return RedirectToAction(nameof(Index));
                    }

                    // Mark customer messages as read when admin opens the chat
                    var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                    var unreadMessages = chatRoom.Messages
                        .Where(m => !m.IsRead && m.SenderId != userId)
                        .ToList();

                    foreach (var message in unreadMessages)
                    {
                        message.IsRead = true;
                    }

                    await _context.SaveChangesAsync();

                    // CRITICAL: Set ViewBag values for the JavaScript
                    ViewBag.RoomId = chatRoom.Id;
                    ViewBag.UserId = userId;
                    ViewBag.UserName = User.Identity.Name;
                    ViewBag.IsAdmin = true;

                    return View(chatRoom);
                }
                catch (Exception ex)
                {
                    TempData["ErrorMessage"] = $"Error loading chat room: {ex.Message}";
                    return RedirectToAction(nameof(Index));
                }
            }

            [HttpPost]
            [ValidateAntiForgeryToken]
            public async Task<JsonResult> SendMessage(int roomId, string message)
            {
                try
                {
                    var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                    var userName = User.Identity.Name;

                    if (string.IsNullOrEmpty(userId))
                    {
                        return Json(new { success = false, error = "User not authenticated" });
                    }

                    if (string.IsNullOrWhiteSpace(message))
                    {
                        return Json(new { success = false, error = "Message cannot be empty" });
                    }

                    var chatMessage = new ChatMessage
                    {
                        ChatRoomId = roomId,
                        SenderId = userId,
                        SenderName = userName,
                        Message = message.Trim(),
                        SentAt = DateTime.Now,
                        IsRead = false
                    };

                    await _context.ChatMessages.AddAsync(chatMessage);

                    var room = await _context.ChatRooms.FindAsync(roomId);
                    if (room != null)
                    {
                        room.LastActivity = DateTime.Now;
                        await _context.SaveChangesAsync();

                        // Note: For SignalR, you'll need to inject IHubContext<ChatHub> in constructor
                        // and uncomment the following lines:
                        /*
                        await _hubContext.Clients.Group(roomId.ToString())
                            .SendAsync("receiveMessage", userName, message, DateTime.Now.ToString("HH:mm"));
                        await _hubContext.Clients.Group(room.CustomerId)
                            .SendAsync("receiveMessage", userName, message, DateTime.Now.ToString("HH:mm"));
                        */

                        return Json(new { success = true, messageId = chatMessage.Id });
                    }

                    return Json(new { success = false, error = "Chat room not found" });
                }
                catch (Exception ex)
                {
                    return Json(new { success = false, error = ex.Message });
                }
            }

            [HttpPost]
            public async Task<JsonResult> MarkMessagesAsRead(int roomId)
            {
                try
                {
                    var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                    var unreadMessages = await _context.ChatMessages
                        .Where(m => m.ChatRoomId == roomId && !m.IsRead && m.SenderId != userId)
                        .ToListAsync();

                    foreach (var message in unreadMessages)
                    {
                        message.IsRead = true;
                    }

                    await _context.SaveChangesAsync();

                    return Json(new { success = true, markedCount = unreadMessages.Count });
                }
                catch (Exception ex)
                {
                    return Json(new { success = false, error = ex.Message });
                }
            }

            [HttpGet]
            public async Task<JsonResult> GetUnreadCount()
            {
                try
                {
                    var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                    var unreadCount = await _context.ChatMessages
                        .CountAsync(m => !m.IsRead && m.SenderId != userId);

                    return Json(new { unreadCount = unreadCount });
                }
                catch (Exception ex)
                {
                    return Json(new { unreadCount = 0 });
                }
            }
        }
    }
}
