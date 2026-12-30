using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Identity.Infrastructure.Persistence.Migrations
{
    public partial class Papers : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "paper_pictures",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    format = table.Column<string>(type: "text", nullable: false),
                    content = table.Column<byte[]>(type: "bytea", nullable: false),
                    kept_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    paper_id = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_paper_pictures", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "papers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    vehicle_id = table.Column<Guid>(type: "uuid", nullable: true),
                    state = table.Column<string>(type: "text", nullable: false),
                    number_content = table.Column<byte[]>(type: "bytea", nullable: true),
                    number_index = table.Column<byte[]>(type: "bytea", nullable: true),
                    last_day = table.Column<DateOnly>(type: "date", nullable: true),
                    pictures = table.Column<string>(type: "jsonb", nullable: false),
                    given_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    refusal_reason = table.Column<string>(type: "text", nullable: true),
                    refusal_note = table.Column<string>(type: "text", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_papers", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_paper_pictures_account_id_kept_at",
                table: "paper_pictures",
                columns: new[] { "account_id", "kept_at" });

            migrationBuilder.CreateIndex(
                name: "ix_paper_pictures_paper_id",
                table: "paper_pictures",
                column: "paper_id");

            migrationBuilder.CreateIndex(
                name: "ix_papers_account_id_kind",
                table: "papers",
                columns: new[] { "account_id", "kind" });

            migrationBuilder.CreateIndex(
                name: "ix_papers_kind_number_index",
                table: "papers",
                columns: new[] { "kind", "number_index" });

            migrationBuilder.CreateIndex(
                name: "ix_papers_state_given_at",
                table: "papers",
                columns: new[] { "state", "given_at" });

            migrationBuilder.CreateIndex(
                name: "ix_papers_vehicle_id",
                table: "papers",
                column: "vehicle_id");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "paper_pictures");

            migrationBuilder.DropTable(
                name: "papers");
        }
    }
}
