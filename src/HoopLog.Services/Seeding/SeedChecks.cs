namespace HoopLog.Services.Seeding
{
    using Microsoft.AspNetCore.Identity;

    // Checks shared by the seeders. Seeding runs at startup, so a failure stops the app with a clear reason.
    internal static class SeedChecks
    {
        // Identity reports problems (for example a password that breaks the password rules) as a failed
        // result, not as an exception. The message uses Identity's reasons; a password is never included.
        public static void EnsureSucceeded(IdentityResult result, string action)
        {
            if (!result.Succeeded)
            {
                var reasons = string.Join(" ", result.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Seeding could not {action}: {reasons}");
            }
        }

        // The services answer false when one of their rules blocks the change.
        public static void EnsureDone(bool done, string action)
        {
            if (!done)
            {
                throw new InvalidOperationException($"Seeding could not {action}.");
            }
        }
    }
}
