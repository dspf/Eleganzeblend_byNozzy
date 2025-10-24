using Eleganzeblend_byNozzy.Data;
using Eleganzeblend_byNozzy.Models;
using Microsoft.AspNetCore.SignalR;

namespace Eleganzeblend_byNozzy.Hubs
{
    public class ChatHub : Hub
    {
        private readonly ApplicationDbContext db;

        public ChatHub(ApplicationDbContext dbContext)
        {
            db = dbContext;
        }

        public override Task OnConnectedAsync()
        {
            Console.WriteLine($"=== CLIENT CONNECTED: {Context.ConnectionId} ===");
            return base.OnConnectedAsync();
        }

        public override Task OnDisconnectedAsync(Exception? exception)
        {
            Console.WriteLine($"=== CLIENT DISCONNECTED: {Context.ConnectionId} ===");
            return base.OnDisconnectedAsync(exception);
        }

        public async Task JoinRoom(int roomId)
        {
            try
            {
                Console.WriteLine($"Joining room: {roomId} for connection: {Context.ConnectionId}");

                // Join the chat room
                await Groups.AddToGroupAsync(Context.ConnectionId, roomId.ToString());

                // Also join personal group for direct messages
                var room = db.ChatRooms.Find(roomId);
                if (room != null)
                {
                    await Groups.AddToGroupAsync(Context.ConnectionId, room.CustomerId);
                    Console.WriteLine($"Also joined personal group: {room.CustomerId}");
                }

                await Clients.Caller.SendCoreAsync("roomJoined", new object[] { roomId });
                Console.WriteLine($"Successfully joined room: {roomId}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error joining room: {ex}");
                await Clients.Caller.SendCoreAsync("showError", new object[] { $"Error joining room: {ex.Message}" });
            }
        }

        public async Task JoinAdminGroup()
        {
            try
            {
                Console.WriteLine($"Joining admin group for connection: {Context.ConnectionId}");
                await Groups.AddToGroupAsync(Context.ConnectionId, "Admins");
                await Clients.Caller.SendCoreAsync("adminJoined", Array.Empty<object>());
                Console.WriteLine($"Successfully joined admin group");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error joining admin group: {ex}");
                await Clients.Caller.SendCoreAsync("showError", new object[] { $"Error joining admin group: {ex.Message}" });
            }
        }

        public async Task SendMessage(int roomId, string message, string senderName, string senderId, bool isAdmin = false)
        {
            try
            {
                Console.WriteLine($"Sending message to room {roomId} from {(isAdmin ? "Admin" : "Customer")}: {message}");
                Console.WriteLine($"Sender: {senderName} ({senderId}), IsAdmin: {isAdmin}");

                // Save to database
                var chatMessage = new ChatMessage
                {
                    ChatRoomId = roomId,
                    SenderId = senderId,
                    SenderName = senderName,
                    Message = message,
                    SentAt = DateTime.Now,
                    IsRead = false
                };

                db.ChatMessages.Add(chatMessage);

                var room = db.ChatRooms.Find(roomId);
                if (room != null)
                {
                    room.LastActivity = DateTime.Now;
                    db.SaveChanges();

                    // Broadcast to room (both admin and customer will receive)
                    await Clients.Group(roomId.ToString()).SendCoreAsync("receiveMessage", new object[] { senderName, message, DateTime.Now.ToString("HH:mm") });
                    Console.WriteLine($"Message broadcast to room group: {roomId}");

                    if (!isAdmin)
                    {
                        // Customer sent message - notify all admins
                        await Clients.Group("Admins").SendCoreAsync("receiveMessage", new object[] { "Customer: " + senderName, message, DateTime.Now.ToString("HH:mm") });
                        Console.WriteLine("Notification sent to Admins group");
                    }
                    else
                    {
                        // Admin sent message - customer will receive through room group
                        Console.WriteLine("Admin message - customer will receive through room group");
                    }

                    await Clients.Caller.SendCoreAsync("messageSent", Array.Empty<object>());
                }
                else
                {
                    await Clients.Caller.SendCoreAsync("showError", new object[] { "Chat room not found" });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error sending message: {ex}");
                await Clients.Caller.SendCoreAsync("showError", new object[] { $"Error: {ex.Message}" });
            }
        }

        // Test method
        public async Task TestConnection()
        {
            await Clients.Caller.SendCoreAsync("testResponse", new object[] { $"Hub is working! Connection ID: {Context.ConnectionId}" });
        }

        protected override void Dispose(bool disposing)
        {
            db?.Dispose();
            base.Dispose(disposing);
        }
    }
}
