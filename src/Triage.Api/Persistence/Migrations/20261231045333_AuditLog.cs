using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Triage.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AuditLog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Decision",
                table: "Events",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Error",
                table: "Events",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Model",
                table: "Events",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Review",
                table: "Events",
                type: "jsonb",
                nullable: true);

            // Written by hand: history can be added to, but not changed, even by a bug in the app.
            // The second trigger is needed because TRUNCATE does not fire row triggers.
            migrationBuilder.Sql(
                """
                CREATE FUNCTION refuse_history_change() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'Referral history cannot be changed';
                END;
                $$;
                CREATE TRIGGER events_are_final BEFORE UPDATE OR DELETE ON "Events"
                    FOR EACH ROW EXECUTE FUNCTION refuse_history_change();
                CREATE TRIGGER events_are_kept BEFORE TRUNCATE ON "Events"
                    FOR EACH STATEMENT EXECUTE FUNCTION refuse_history_change();
                """
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP TRIGGER events_are_final ON "Events";
                DROP TRIGGER events_are_kept ON "Events";
                DROP FUNCTION refuse_history_change();
                """
            );

            migrationBuilder.DropColumn(
                name: "Decision",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "Error",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "Model",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "Review",
                table: "Events");
        }
    }
}
