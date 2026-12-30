using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Evidence.Infrastructure.Persistence.Migrations
{
    public partial class RideLessons : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "lessons",
                table: "rides",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "lessons",
                table: "rides");
        }
    }
}
