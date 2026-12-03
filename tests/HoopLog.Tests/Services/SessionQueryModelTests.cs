namespace HoopLog.Tests.Services
{
    using System.ComponentModel.DataAnnotations;
    using HoopLog.Services.Models;

    public class SessionQueryModelTests
    {
        private static readonly DateTime Day = new(2026, 11, 1);

        // HasFilters (decides between "No sessions match your search." and the first-session message)

        [Fact]
        public void HasFilters_NothingSet_IsFalse()
        {
            Assert.False(new SessionQueryModel().HasFilters);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void HasFilters_BlankSearch_IsFalse(string search)
        {
            Assert.False(new SessionQueryModel { Search = search }.HasFilters);
        }

        [Fact]
        public void HasFilters_OnlyAPageNumber_IsFalse()
        {
            Assert.False(new SessionQueryModel { Page = 3 }.HasFilters);
        }

        [Fact]
        public void HasFilters_Search_IsTrue()
        {
            Assert.True(new SessionQueryModel { Search = "gym" }.HasFilters);
        }

        [Fact]
        public void HasFilters_OnlyFrom_IsTrue()
        {
            Assert.True(new SessionQueryModel { From = Day }.HasFilters);
        }

        [Fact]
        public void HasFilters_OnlyTo_IsTrue()
        {
            Assert.True(new SessionQueryModel { To = Day }.HasFilters);
        }

        // Validation (Validate, together with the attributes, as MVC runs them for ModelState)

        [Fact]
        public void Validate_FromAfterTo_ReportsTheErrorOnFrom()
        {
            var errors = ValidateModel(new SessionQueryModel { From = Day.AddDays(1), To = Day });

            var error = Assert.Single(errors);
            Assert.Equal("The start date cannot be after the end date.", error.ErrorMessage);
            Assert.Equal(new[] { nameof(SessionQueryModel.From) }, error.MemberNames);
        }

        [Theory]
        [InlineData(0, 0)]       // a single day
        [InlineData(0, 7)]       // a week
        [InlineData(0, null)]    // only a start date
        [InlineData(null, 0)]    // only an end date
        [InlineData(null, null)] // no dates
        public void Validate_PossibleDateRanges_HaveNoErrors(int? fromDay, int? toDay)
        {
            var query = new SessionQueryModel
            {
                From = fromDay is { } f ? Day.AddDays(f) : null,
                To = toDay is { } t ? Day.AddDays(t) : null
            };

            Assert.Empty(ValidateModel(query));
        }

        [Fact]
        public void Validate_SearchOf100Characters_HasNoErrors()
        {
            Assert.Empty(ValidateModel(new SessionQueryModel { Search = new string('a', 100) }));
        }

        [Fact]
        public void Validate_SearchOf101Characters_ReportsTheErrorOnSearch()
        {
            var errors = ValidateModel(new SessionQueryModel { Search = new string('a', 101) });

            var error = Assert.Single(errors);
            Assert.Equal(new[] { nameof(SessionQueryModel.Search) }, error.MemberNames);
        }

        // Runs the attributes and then Validate, the way the data annotations validator does.
        private static List<ValidationResult> ValidateModel(SessionQueryModel query)
        {
            var errors = new List<ValidationResult>();
            Validator.TryValidateObject(query, new ValidationContext(query), errors, validateAllProperties: true);
            return errors;
        }
    }
}
