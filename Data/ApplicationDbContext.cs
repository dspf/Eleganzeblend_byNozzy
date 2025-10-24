using Eleganzeblend_byNozzy.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

namespace Eleganzeblend_byNozzy.Data
{
    // You can add profile data for the user by adding more properties to your ApplicationUser class, please visit https://go.microsoft.com/fwlink/?LinkID=317594 to learn more.
    public class ApplicationUser : IdentityUser
    {
        // Additional properties you might want
        public DateTime DateCreated { get; set; }
        public bool IsActive { get; set; }
        public string Address { get; set; }
        // Add these properties for customer profile

        public string City { get; set; }
        public string PostalCode { get; set; }



        // Navigation properties
        public virtual ICollection<Order> Orders { get; set; }

        public ApplicationUser()
        {
            DateCreated = DateTime.Now;
            IsActive = true;
        }
        [Required]
        [StringLength(50)]
        public string FirstName { get; set; }

        [Required]
        [StringLength(50)]
        public string LastName { get; set; }
        public async Task<ClaimsIdentity> GenerateUserIdentityAsync(UserManager<ApplicationUser> manager)
        {
            // .NET Core Identity does not have CreateIdentityAsync or DefaultAuthenticationTypes.
            // Instead, you should manually create the ClaimsIdentity.
            var authenticationType = "ApplicationCookie"; // or use IdentityConstants.ApplicationScheme if available
            var userIdentity = new ClaimsIdentity(authenticationType);
            userIdentity.AddClaim(new Claim(ClaimTypes.NameIdentifier, this.Id));
            userIdentity.AddClaim(new Claim(ClaimTypes.Name, this.UserName));
            // Add custom user claims here if needed
            return await Task.FromResult(userIdentity);
        }
    }

    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public static ApplicationDbContext Create(DbContextOptions<ApplicationDbContext> options)
        {
            return new ApplicationDbContext(options);
        }

        // Existing DbSets
        public DbSet<Product> Products { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderItem> OrderItems { get; set; }
        public DbSet<Review> Reviews { get; set; }
        public DbSet<Category> Categories { get; set; }
        public DbSet<Department> Departments { get; set; }
        public DbSet<AdminNotification> AdminNotifications { get; set; }

        // New Chat DbSets
        public DbSet<ChatRoom> ChatRooms { get; set; }
        public DbSet<ChatMessage> ChatMessages { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);


            // Seed Categories
            modelBuilder.Entity<Category>().HasData(
                new Category { Id = 1, Name = "Traditional Attire" },
                new Category { Id = 2, Name = "Modern African Wear" },
                new Category { Id = 3, Name = "Ankara Prints" },
                new Category { Id = 4, Name = "Dashikis" },
                new Category { Id = 5, Name = "Kente Clothing" },
                new Category { Id = 6, Name = "African Dresses" },
                new Category { Id = 7, Name = "African Shirts" },
                new Category { Id = 8, Name = "Headwraps & Gele" },
                new Category { Id = 9, Name = "African Accessories" },
                new Category { Id = 10, Name = "African Footwear" },
                new Category { Id = 11, Name = "Beadwork & Jewelry" },
                new Category { Id = 12, Name = "African Children's Wear" }
            );

            // Seed Departments
            modelBuilder.Entity<Department>().HasData(
                new Department { Id = 1, Name = "Women's Fashion" },
                new Department { Id = 2, Name = "Men's Fashion" },
                new Department { Id = 3, Name = "Children's Fashion" },
                new Department { Id = 4, Name = "Unisex Collection" },
                new Department { Id = 5, Name = "Traditional Wear" },
                new Department { Id = 6, Name = "Contemporary African" },
                new Department { Id = 7, Name = "Wedding & Special Occasion" },
                new Department { Id = 8, Name = "Casual Wear" },
                new Department { Id = 9, Name = "Formal African Wear" },
                new Department { Id = 10, Name = "Accessories Department" }
            );

            // --- Configure DateTime precision ---
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var property in entityType.GetProperties())
                {
                    if (property.ClrType == typeof(DateTime) || property.ClrType == typeof(DateTime?))
                    {
                        property.SetColumnType("datetime2");
                    }
                }
            }

            // --- ChatRoom configurations ---
            modelBuilder.Entity<ChatRoom>(entity =>
            {
                entity.HasKey(cr => cr.Id);

                entity.HasOne(cr => cr.Admin)
                    .WithMany()
                    .HasForeignKey(cr => cr.AdminId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(cr => cr.Customer)
                    .WithMany()
                    .HasForeignKey(cr => cr.CustomerId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasMany(cr => cr.Messages)
                    .WithOne(m => m.ChatRoom)
                    .HasForeignKey(m => m.ChatRoomId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // --- ChatMessage configurations ---
            modelBuilder.Entity<ChatMessage>(entity =>
            {
                entity.HasKey(cm => cm.Id);

                entity.HasOne(cm => cm.Sender)
                    .WithMany()
                    .HasForeignKey(cm => cm.SenderId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.Property(cm => cm.Message)
                    .IsRequired()
                    .HasMaxLength(1000);

                entity.Property(cm => cm.SenderName)
                    .IsRequired()
                    .HasMaxLength(256);
            });

            // --- Product configurations ---
            modelBuilder.Entity<Product>(entity =>
            {
                entity.Property(p => p.Price)
                      .HasColumnType("decimal(18,2)");
            });

            // --- Order configurations ---
            modelBuilder.Entity<Order>(entity =>
            {
                entity.Property(o => o.TotalPrice)
                      .HasColumnType("decimal(18,2)");
            });

            // --- OrderItem configurations ---
            modelBuilder.Entity<OrderItem>(entity =>
            {
                entity.Property(oi => oi.Price)
                      .HasColumnType("decimal(18,2)");

                // Relationship: OrderItem -> Order (cascade delete is fine)
                entity.HasOne(oi => oi.Order)
                      .WithMany(o => o.OrderItems)
                      .HasForeignKey(oi => oi.OrderId)
                      .OnDelete(DeleteBehavior.Cascade);

                // Relationship: OrderItem -> Product
                // Use Restrict here to avoid multiple cascade paths when Product -> Order also cascades
                entity.HasOne(oi => oi.Product)
                      .WithMany(p => p.OrderItems)
                      .HasForeignKey(oi => oi.ProductId)
                      .OnDelete(DeleteBehavior.Restrict);
            });
        }

    }


}
