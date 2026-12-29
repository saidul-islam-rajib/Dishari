using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Evidence.Infrastructure.Persistence.Migrations
{
    public partial class SenderNumbers : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "lacks_number",
                table: "senders",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "lacks_number",
                table: "senders");
        }
    }
}
