using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoopLog.Migrations
{
    /// <inheritdoc />
    public partial class AddCheckConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_TrainingSessions_DurationMinutes",
                table: "TrainingSessions",
                sql: "[DurationMinutes] > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_DrillResults_Attempts",
                table: "DrillResults",
                sql: "[Attempts] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_DrillResults_Makes",
                table: "DrillResults",
                sql: "[Makes] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_DrillResults_MakesNotAboveAttempts",
                table: "DrillResults",
                sql: "[Makes] <= [Attempts]");

            migrationBuilder.AddCheckConstraint(
                name: "CK_DrillResults_Value",
                table: "DrillResults",
                sql: "[Value] >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_TrainingSessions_DurationMinutes",
                table: "TrainingSessions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_DrillResults_Attempts",
                table: "DrillResults");

            migrationBuilder.DropCheckConstraint(
                name: "CK_DrillResults_Makes",
                table: "DrillResults");

            migrationBuilder.DropCheckConstraint(
                name: "CK_DrillResults_MakesNotAboveAttempts",
                table: "DrillResults");

            migrationBuilder.DropCheckConstraint(
                name: "CK_DrillResults_Value",
                table: "DrillResults");
        }
    }
}
