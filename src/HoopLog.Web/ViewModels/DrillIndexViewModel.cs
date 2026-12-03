namespace HoopLog.ViewModels
{
    using Data.Models;
    using Services.Models;

    public class DrillIndexViewModel
    {
        public DrillQueryModel Query { get; set; } = new();

        public int Page { get; set; } = 1;

        public int TotalPages { get; set; } = 1;

        public IEnumerable<TeamDrillGroupViewModel> TeamGroups { get; set; } = new List<TeamDrillGroupViewModel>();
    }

    public class TeamDrillGroupViewModel
    {
        public Team Team { get; set; } = null!;

        public IEnumerable<Drill> Drills { get; set; } = new List<Drill>();
    }
}
