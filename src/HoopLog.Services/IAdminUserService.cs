namespace HoopLog.Services
{
    using HoopLog.Services.Models;

    public interface IAdminUserService
    {
        Task<PagedResult<AdminUserViewModel>> GetUsersAsync(AdminUserQueryModel query);
    }
}
