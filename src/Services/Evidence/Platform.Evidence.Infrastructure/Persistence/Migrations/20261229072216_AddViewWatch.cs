using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Evidence.Infrastructure.Persistence.Migrations
{
    public partial class AddViewWatch : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "staff_viewers",
                columns: table => new
                {
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stopped_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_staff_viewers", x => x.account_id);
                });

            migrationBuilder.CreateTable(
                name: "viewed_files",
                columns: table => new
                {
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    upload_id = table.Column<Guid>(type: "uuid", nullable: false),
                    viewed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_viewed_files", x => new { x.account_id, x.upload_id });
                });

            migrationBuilder.CreateIndex(
                name: "ix_viewed_files_account_id_viewed_at",
                table: "viewed_files",
                columns: new[] { "account_id", "viewed_at" });

            migrationBuilder.CreateIndex(
                name: "ix_viewed_files_viewed_at",
                table: "viewed_files",
                column: "viewed_at");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "staff_viewers");

            migrationBuilder.DropTable(
                name: "viewed_files");
        }
    }
}
