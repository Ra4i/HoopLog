namespace HoopLog.Areas.Administration.Models
{
    using Services.Models;

    public class UserListViewModel
    {
        public AdminUserQueryModel Query { get; set; } = new();

        public PagedResult<AdminUserViewModel> Users { get; set; } = null!;

        // The signed-in administrator, who gets no role buttons on their own row.
        public string CurrentUserId { get; set; } = null!;
    }
}
