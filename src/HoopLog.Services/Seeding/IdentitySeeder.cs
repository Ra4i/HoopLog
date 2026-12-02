namespace HoopLog.Services.Seeding
{
    using Data.Models;
    using Microsoft.AspNetCore.Identity;
    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Options;

    // Creates the site-wide roles and the administrator account when the app starts.
    // It only adds what is missing, so it is safe to run on every start: existing roles
    // and accounts are kept, and the password of an existing account is never changed.
    public class IdentitySeeder
    {
        private const string AdminDisplayName = "Administrator";

        private readonly UserManager<User> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly SeedOptions _options;
        private readonly ILogger<IdentitySeeder> _logger;

        public IdentitySeeder(
            UserManager<User> userManager,
            RoleManager<IdentityRole> roleManager,
            IOptions<SeedOptions> options,
            ILogger<IdentitySeeder> logger)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _options = options.Value;
            _logger = logger;
        }

        public async Task SeedAsync()
        {
            foreach (var role in RoleNames.All)
            {
                if (!await _roleManager.RoleExistsAsync(role))
                {
                    EnsureSucceeded(await _roleManager.CreateAsync(new IdentityRole(role)), $"create the {role} role");
                }
            }

            await SeedAdministratorAsync();
        }

        private async Task SeedAdministratorAsync()
        {
            var email = _options.AdminEmail?.Trim();
            var password = _options.AdminPassword;

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                _logger.LogWarning("Seed:AdminEmail or Seed:AdminPassword is not set, so no administrator account was seeded.");
                return;
            }

            var admin = await _userManager.FindByEmailAsync(email);
            if (admin is null)
            {
                // Same shape as an account created by registration: the email is also the user name.
                admin = new User { UserName = email, Email = email, DisplayName = AdminDisplayName };
                EnsureSucceeded(await _userManager.CreateAsync(admin, password), "create the administrator account");
                _logger.LogInformation("Seeded the administrator account {Email}.", email);
            }

            // The administrator also gets the User role, so removing Administrator later leaves a normal account.
            foreach (var role in new[] { RoleNames.User, RoleNames.Administrator })
            {
                if (!await _userManager.IsInRoleAsync(admin, role))
                {
                    EnsureSucceeded(await _userManager.AddToRoleAsync(admin, role), $"add the administrator to the {role} role");
                }
            }
        }

        // Identity reports problems (for example a password that breaks the password rules) as a failed
        // result, not as an exception. Startup stops with Identity's reasons; the password is never included.
        private static void EnsureSucceeded(IdentityResult result, string action)
        {
            if (!result.Succeeded)
            {
                var reasons = string.Join(" ", result.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Seeding could not {action}: {reasons}");
            }
        }
    }
}
