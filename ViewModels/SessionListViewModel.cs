namespace HoopLog.ViewModels
{
    using Data.Models;

    public class SessionListViewModel
    {
        public SessionQueryModel Query { get; set; } = new();

        public PagedResult<TrainingSession> Sessions { get; set; } = null!;
    }
}
