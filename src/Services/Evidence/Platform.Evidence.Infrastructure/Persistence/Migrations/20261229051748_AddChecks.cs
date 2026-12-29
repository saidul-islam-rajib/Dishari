using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Evidence.Infrastructure.Persistence.Migrations
{
    public partial class AddChecks : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "checked_by",
                table: "uploads",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "checked_bytes",
                table: "uploads",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<string>(
                name: "checked_type",
                table: "uploads",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "refusal",
                table: "uploads",
                type: "text",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "checked_by",
                table: "uploads");

            migrationBuilder.DropColumn(
                name: "checked_bytes",
                table: "uploads");

            migrationBuilder.DropColumn(
                name: "checked_type",
                table: "uploads");

            migrationBuilder.DropColumn(
                name: "refusal",
                table: "uploads");
        }
    }
}
