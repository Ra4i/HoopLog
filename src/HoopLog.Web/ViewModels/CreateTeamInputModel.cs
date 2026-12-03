namespace HoopLog.ViewModels
{
    using System.ComponentModel.DataAnnotations;
    public class CreateTeamInputModel
    {
        // The service trims the name before saving it, so the minimum length has to hold without the
        // spaces at the start and end: the pattern asks for a visible character first and last.
        [Required, StringLength(100, MinimumLength = 2)]
        [RegularExpression(@"^\s*\S.*\S\s*$",
            ErrorMessage = "Team name must have at least 2 characters, not counting spaces at the start or end.")]
        [Display(Name = "Team name")]
        public string Name { get; set; } = null!;
    }
}
