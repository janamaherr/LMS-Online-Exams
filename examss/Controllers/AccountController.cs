using examss.Data;
using examss.Models;
using examss.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;


namespace examss.Controllers
{
    public class AccountController : Controller
    {
        private readonly SignInManager<Users> signInManager;
        private readonly UserManager<Users> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly AppDbContext _context;
        private readonly IConfiguration configuration;
        private readonly ILogger<HomeController> _logger;

        public AccountController(SignInManager<Users> signInManager, UserManager<Users> userManager, RoleManager<IdentityRole> roleManager, IConfiguration configuration, ILogger<HomeController> logger, AppDbContext context)
        {
            this.signInManager = signInManager;
            _userManager = userManager;
            _roleManager = roleManager;
            this.configuration = configuration;
            _logger = logger;
            _context = context;
        }


        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }
            var result = await signInManager.PasswordSignInAsync(model.Email, model.Password, model.RememberMe, lockoutOnFailure: false);
            if (result.Succeeded)
            {
                string connectionString = configuration.GetConnectionString("DefaultConnection");

                using (SqlConnection connection = new SqlConnection(connectionString))
                {
                    await connection.OpenAsync();

                    using (var command = new SqlCommand(
                        "SELECT user_id FROM [User] WHERE email = @Email", connection))
                    {
                        command.Parameters.AddWithValue("@Email", model.Email);

                        var userId = await command.ExecuteScalarAsync();

                        if (userId != null)
                        {
                            HttpContext.Session.SetInt32("UserId", Convert.ToInt32(userId));
                        }
                    }
                    if (User.IsInRole("Admin"))
                    {
                        return RedirectToAction("AdminPage", "Admin");
                    }
                    if (User.IsInRole("User"))
                    {
                        return RedirectToAction("UserPage", "User");
                    }
                }
            }
                ModelState.AddModelError(string.Empty, "Invalid Login attempt");
                return View(model);
            

        }


        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = new Users  
            {
                FullName = model.Name,
                UserName = model.Email,
                NormalizedUserName = model.Email.ToUpper(),  
                Email = model.Email,
                NormalizedEmail = model.Email.ToUpper()     
            };

            var result = await _userManager.CreateAsync(user, model.Password);

            if (result.Succeeded)
            {
                string connectionString = configuration.GetConnectionString("DefaultConnection");

                using (SqlConnection connection = new SqlConnection(connectionString))
                {
                    connection.Open();
                    using (var command = new SqlCommand(
                        "INSERT INTO [User] (email, password) VALUES (@email, @password)",
                        connection))
                    {
                        command.Parameters.AddWithValue("@email", model.Email);
                        command.Parameters.AddWithValue("@password", model.Password); // Remember to hash this!
                        command.ExecuteNonQuery();
                    }
                }

                var roleExists = await _roleManager.RoleExistsAsync("User");

                if (!roleExists)
                {
                    var role = new IdentityRole("User");
                    await _roleManager.CreateAsync(role);
                }

                await _userManager.AddToRoleAsync(user, "User");

                await signInManager.SignInAsync(user, isPersistent: false);
                return RedirectToAction("Login", "Account");
             }

                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                return View(model);
            
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await signInManager.SignOutAsync();
            HttpContext.Session.Clear();
            return RedirectToAction("Index", "Home");
        }
    }
}







 