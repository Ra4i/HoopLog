namespace HoopLog.Data.Models
{
    // Names of the site-wide Identity roles, stored in the AspNetRoles table.
    // They are separate from TeamRole (Coach, Player), which applies inside one team only.
    public static class RoleNames
    {
        public const string User = "User";

        public const string Administrator = "Administrator";

        public static readonly IReadOnlyList<string> All = new[] { User, Administrator };
    }
}
