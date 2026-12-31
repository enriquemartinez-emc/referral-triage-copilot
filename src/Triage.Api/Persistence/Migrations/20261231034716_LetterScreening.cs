using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Triage.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LetterScreening : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "HiddenText",
                table: "Referrals",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HiddenText",
                table: "Referrals");
        }
    }
}
