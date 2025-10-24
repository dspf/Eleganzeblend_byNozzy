using Microsoft.AspNetCore.Identity;

namespace Eleganzeblend_byNozzy.Data
{
    public static class DbInitializer
    {
        public static async Task CreateRolesAndUsersAsync(IServiceProvider serviceProvider)
        {
            var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();

            // --- Create Roles ---
            string[] roleNames = { "Admin", "Customer" };
            foreach (var roleName in roleNames)
            {
                if (!await roleManager.RoleExistsAsync(roleName))
                {
                    await roleManager.CreateAsync(new IdentityRole(roleName));
                }
            }

            // --- Create Admin User ---
            var adminEmail = "admin@system.com";
            var adminUser = await userManager.FindByEmailAsync(adminEmail);
            if (adminUser == null)
            {
                var user = new ApplicationUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    FirstName = "System",
                    LastName = "Administrator",
                    PhoneNumber = "0123456789",
                    EmailConfirmed = true,
                    DateCreated = DateTime.Now,
                    IsActive = true
                };

                var result = await userManager.CreateAsync(user, "Admin@123");
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(user, "Admin");
                }
            }

            // --- Create 3 Customers ---
            var customers = new[]
            {
                new { Email = "customer1@example.com", Password = "Customer@123", FirstName = "John", LastName = "Customer", Phone = "0831111111" },
                new { Email = "customer2@example.com", Password = "Customer@123", FirstName = "Jane", LastName = "Customer", Phone = "0832222222" },
                new { Email = "customer3@example.com", Password = "Customer@123", FirstName = "Mike", LastName = "Customer", Phone = "0833333333" }
            };

            foreach (var c in customers)
            {
                var existing = await userManager.FindByEmailAsync(c.Email);
                if (existing == null)
                {
                    var user = new ApplicationUser
                    {
                        UserName = c.Email,
                        Email = c.Email,
                        FirstName = c.FirstName,
                        LastName = c.LastName,
                        PhoneNumber = c.Phone,
                        EmailConfirmed = true,
                        DateCreated = DateTime.Now,
                        IsActive = true
                    };

                    var result = await userManager.CreateAsync(user, c.Password);
                    if (result.Succeeded)
                    {
                        await userManager.AddToRoleAsync(user, "Customer");
                    }
                }
            }
        }
    }
}
