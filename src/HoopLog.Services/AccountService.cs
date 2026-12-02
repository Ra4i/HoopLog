namespace HoopLog.Services
{
    using Data;
    using Data.Models;
    using Microsoft.AspNetCore.Identity;

    public class AccountService : IAccountService
    {
        private readonly HoopLogDbContext _db;
        private readonly UserManager<User> _userManager;

        public AccountService(HoopLogDbContext db, UserManager<User> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        // Creates the account and gives it the User role. These are two separate saves, so they run
        // in one transaction: either both are kept or neither is, and no account is left without its role.
        // UserManager saves through this same DbContext (both are scoped to the request), so it joins the transaction.
        public async Task<IdentityResult> RegisterAsync(User user, string password)
        {
            await using var transaction = await _db.Database.BeginTransactionAsync();

            var result = await _userManager.CreateAsync(user, password);
            if (result.Succeeded)
            {
                result = await _userManager.AddToRoleAsync(user, RoleNames.User);
            }

            if (result.Succeeded)
            {
                await transaction.CommitAsync();
            }

            // Without a commit, disposing the transaction rolls back everything saved inside it.
            // That also happens when one of the calls above throws.
            return result;
        }
    }
}
