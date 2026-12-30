using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Triage.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LetterPdfs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Pdfs",
                columns: table => new
                {
                    ReferralId = table.Column<string>(type: "character varying(40)", nullable: false),
                    Content = table.Column<byte[]>(type: "bytea", nullable: false),
                    Words = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Pdfs", x => x.ReferralId);
                    table.ForeignKey(
                        name: "FK_Pdfs_Referrals_ReferralId",
                        column: x => x.ReferralId,
                        principalTable: "Referrals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Pdfs");
        }
    }
}
