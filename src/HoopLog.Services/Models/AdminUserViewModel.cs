namespace HoopLog.Services.Models
{
    // One row of the administrator's user list.
    public class AdminUserViewModel
    {
        public string Id { get; set; } = null!;

        public string DisplayName { get; set; } = null!;

        public string? Email { get; set; }

        public bool IsAdministrator { get; set; }
    }
}
