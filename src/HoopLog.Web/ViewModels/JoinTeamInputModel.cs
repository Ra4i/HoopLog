namespace HoopLog.ViewModels
{
    using System.ComponentModel.DataAnnotations;
    public class JoinTeamInputModel 
    {
        // Join codes are made of letters and digits only. Lower case is accepted, because the
        // service upper-cases the code before looking it up.
        [Required, StringLength(8, MinimumLength = 8)]
        [RegularExpression("^[A-Za-z0-9]*$", ErrorMessage = "Team code can only contain letters and digits.")]
        [Display(Name = "Team code")]
        public string Code { get; set; } = null!;
    }
}
