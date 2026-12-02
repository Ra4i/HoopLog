namespace HoopLog.Services.Models
{
    using System.ComponentModel.DataAnnotations;

    // Search, date filter and page number of the session list, bound from the query string.
    public class SessionQueryModel : IValidatableObject
    {
        [StringLength(100)]
        public string? Search { get; set; }

        [DataType(DataType.Date)]
        public DateTime? From { get; set; }

        [DataType(DataType.Date)]
        public DateTime? To { get; set; }

        public int Page { get; set; } = 1;

        public bool HasFilters => !string.IsNullOrWhiteSpace(Search) || From.HasValue || To.HasValue;

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (From > To)
            {
                yield return new ValidationResult(
                    "The start date cannot be after the end date.", new[] { nameof(From) });
            }
        }
    }
}
