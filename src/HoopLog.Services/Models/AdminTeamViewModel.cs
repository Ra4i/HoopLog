namespace HoopLog.Services.Models
{
    // One row of the administrator's team overview. The join code is left out on purpose:
    // the overview is read-only and does not need it.
    public class AdminTeamViewModel
    {
        public int Id { get; set; }

        public string Name { get; set; } = null!;

        public DateTime CreatedAt { get; set; }

        public int CoachCount { get; set; }

        public int PlayerCount { get; set; }
    }
}
