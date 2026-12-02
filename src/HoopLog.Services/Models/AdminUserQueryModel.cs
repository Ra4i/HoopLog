namespace HoopLog.Services.Models
{
    using System.ComponentModel.DataAnnotations;

    // Search text and page number of the administrator's user list, bound from the query string.
    public class AdminUserQueryModel
    {
        [StringLength(100)]
        public string? Search { get; set; }

        public int Page { get; set; } = 1;

        public bool HasSearch => !string.IsNullOrWhiteSpace(Search);
    }
}
