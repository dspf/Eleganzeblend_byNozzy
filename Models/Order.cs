using Eleganzeblend_byNozzy.Data;
using Microsoft.CodeAnalysis;

namespace Eleganzeblend_byNozzy.Models
{
    public class Order
    {
        public int Id { get; set; }

        public string CustomerId { get; set; }
        public virtual ApplicationUser Customer { get; set; }

        public string DeliveryAddress { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }

        public DateTime? DeliveryDate { get; set; }

        public DateTime? OrderDate { get; set; }   // <-- nullable
        public decimal TotalPrice { get; set; }
        public string PaymentStatus { get; set; }


        public virtual ICollection<OrderItem> OrderItems { get; set; }
        public Product Products { get; set; }

        // Courier information (PEP)
        public string CourierName { get; set; } = "PEP";
        public string CourierTrackingNumber { get; set; }
        public string CourierStatus { get; set; }
        public DateTime? ShippedDate { get; set; }
        public DateTime? EstimatedDeliveryDate { get; set; }
        public DateTime? DeliveredDate { get; set; }

        // Driver information (optional)



        // Priority field for shipping
        public string Priority { get; set; } // "Urgent" or "Normal"

        // Delivery status tracking
        public string DeliveryStatus { get; set; } // Values: "Pending", "Processing", "Shipped", "Delivered", "Cancelled"
        public string DeliveryOtp { get; set; } // OTP for delivery verification
        public DateTime? OtpGeneratedAt { get; set; } // When the OTP was generated
        public string UserId { get; internal set; }
        public DateTime DateCreated { get; internal set; }
        public string Status { get; internal set; }
    }
}
