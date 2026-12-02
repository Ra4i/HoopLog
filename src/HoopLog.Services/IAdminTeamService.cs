namespace HoopLog.Services
{
    using HoopLog.Services.Models;

    public interface IAdminTeamService
    {
        Task<PagedResult<AdminTeamViewModel>> GetTeamsAsync(int page);
    }
}
