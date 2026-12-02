namespace HoopLog.Areas.Administration.Models
{
    using Services.Models;

    public class UserListViewModel
    {
        public AdminUserQueryModel Query { get; set; } = new();

        public PagedResult<AdminUserViewModel> Users { get; set; } = null!;
    }
}
