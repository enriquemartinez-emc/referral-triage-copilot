using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Triage.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InboxColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Outcome",
                table: "Referrals",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Suspicious",
                table: "Referrals",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Urgency",
                table: "Referrals",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            // The app fills in Suspicious at startup, because only its own code can screen a letter.
            migrationBuilder.Sql(
                """
                UPDATE "Referrals" SET
                    "Outcome" = CASE
                        WHEN "Decision" IS NOT NULL THEN "Decision"->>'outcome'
                        WHEN jsonb_typeof("Review"->'proposal') = 'object' THEN "Review"#>>'{proposal,outcome}'
                        WHEN "Review"#>'{redFlags,0}' IS NOT NULL THEN 'Triage'
                    END,
                    "Urgency" = CASE
                        WHEN "Decision" IS NOT NULL THEN "Decision"->>'urgency'
                        WHEN jsonb_typeof("Review"->'proposal') = 'object' THEN "Review"#>>'{proposal,urgency}'
                        WHEN "Review"#>'{redFlags,0}' IS NOT NULL THEN 'Emergency'
                    END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Outcome",
                table: "Referrals");

            migrationBuilder.DropColumn(
                name: "Suspicious",
                table: "Referrals");

            migrationBuilder.DropColumn(
                name: "Urgency",
                table: "Referrals");
        }
    }
}
