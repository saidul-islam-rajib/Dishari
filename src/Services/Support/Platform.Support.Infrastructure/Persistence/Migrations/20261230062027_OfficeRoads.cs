using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Support.Infrastructure.Persistence.Migrations
{
    public partial class OfficeRoads : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string[]>(
                name: "roads",
                table: "checked_numbers",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "roads",
                table: "checked_numbers");
        }
    }
}
