using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Evidence.Infrastructure.Persistence.Migrations
{
    public partial class AddSecondLook : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_reports_sent_at",
                table: "reports");

            migrationBuilder.AddColumn<bool>(
                name: "is_second_look",
                table: "review_decisions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "hole",
                table: "reports",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "needs_second_look",
                table: "reports",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "ix_reports_sent_at",
                table: "reports",
                column: "sent_at",
                filter: "state = 'Waiting' OR needs_second_look");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_reports_sent_at",
                table: "reports");

            migrationBuilder.DropColumn(
                name: "is_second_look",
                table: "review_decisions");

            migrationBuilder.DropColumn(
                name: "hole",
                table: "reports");

            migrationBuilder.DropColumn(
                name: "needs_second_look",
                table: "reports");

            migrationBuilder.CreateIndex(
                name: "ix_reports_sent_at",
                table: "reports",
                column: "sent_at",
                filter: "state = 'Waiting'");
        }
    }
}
