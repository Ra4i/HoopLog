namespace HoopLog.Services.Seeding
{
    // Values of the "Seed" configuration section. They can come from appsettings.json,
    // environment variables or the .env file (for example Seed__AdminPassword=...).
    public class SeedOptions
    {
        public const string SectionName = "Seed";

        public string? AdminEmail { get; set; }

        public string? AdminPassword { get; set; }

        // Shared password of the demo accounts. When it is empty, no demo data is seeded.
        public string? DemoPassword { get; set; }
    }
}
