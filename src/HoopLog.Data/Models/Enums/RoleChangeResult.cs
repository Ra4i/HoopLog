namespace HoopLog.Data.Models.Enums
{
    // Outcome of giving or removing the Administrator role.
    public enum RoleChangeResult
    {
        Changed = 0,
        NotFound = 1,
        NoChange = 2,
        OwnRole = 3,
        LastAdministrator = 4
    }
}
