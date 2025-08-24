using examss.Data;
using examss.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace UserRoles.Services
{
    public class SeedService
    {
        public static async Task SeedDatabase(IServiceProvider services)
        {
            using var scope = services.CreateScope();
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<SeedService>>();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Users>>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

            logger.LogInformation("Seeding database...");

            // 1. Ensure DB is created
            await context.Database.EnsureCreatedAsync();
            logger.LogInformation("Database ensured.");

            // 2. Seed Roles
            await SeedRolesAsync(roleManager, logger);

            // 3. Seed Admin User
            await SeedAdminUserAsync(userManager, logger);
        }

        private static async Task SeedRolesAsync(RoleManager<IdentityRole> roleManager, ILogger logger)
        {
            string[] roles = { "Admin", "User" };
            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                    logger.LogInformation($"Created role: {role}");
                }
            }
        }

        private static async Task SeedAdminUserAsync(UserManager<Users> userManager, ILogger logger)
        {
            string adminEmail = "admin@email.com";
            string adminPassword = "Admin@123"; // Make sure this meets your password requirements

            try
            {
                // Check if admin already exists
                var adminUser = await userManager.FindByEmailAsync(adminEmail);

                if (adminUser == null)
                {
                    adminUser = new Users
                    {
                        FullName = "Admin",
                        UserName = adminEmail,
                        Email = adminEmail,
                        NormalizedEmail = adminEmail.ToUpperInvariant(),
                        NormalizedUserName = adminEmail.ToUpperInvariant(),
                        EmailConfirmed = true,
                        SecurityStamp = Guid.NewGuid().ToString()
                    };

                    // Create the user
                    var createResult = await userManager.CreateAsync(adminUser, adminPassword);

                    if (createResult.Succeeded)
                    {
                        logger.LogInformation("Admin user created successfully.");

                        // Assign admin role
                        var roleResult = await userManager.AddToRoleAsync(adminUser, "Admin");
                        if (!roleResult.Succeeded)
                        {
                            logger.LogError("Failed to assign admin role: " +
                                string.Join(", ", roleResult.Errors.Select(e => e.Description)));
                        }
                    }
                    else
                    {
                        logger.LogError("Failed to create admin user: " +
                            string.Join(", ", createResult.Errors.Select(e => e.Description)));
                    }
                }
                else
                {
                    logger.LogInformation("Admin user already exists.");
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "An unexpected error occurred while creating admin user");
            }
        }
    }
}