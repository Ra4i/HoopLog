namespace HoopLog.Services
{
    using Data.Models;
    using Microsoft.AspNetCore.Identity;

    public interface IAccountService
    {
        Task<IdentityResult> RegisterAsync(User user, string password);
    }
}
