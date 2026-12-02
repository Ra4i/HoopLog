namespace HoopLog.Services
{
    using Data.Models.Enums;
    using HoopLog.Services.Models;

    public interface IAdminUserService
    {
        Task<PagedResult<AdminUserViewModel>> GetUsersAsync(AdminUserQueryModel query);
        Task<RoleChangeResult> PromoteAsync(string userId);
        Task<RoleChangeResult> DemoteAsync(string userId, string requesterId);
    }
}
