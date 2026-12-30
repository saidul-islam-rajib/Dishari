using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Rides.Infrastructure.Persistence.Migrations
{
    public partial class Changes : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "change",
                table: "trips",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "changes",
                table: "trips",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "riders",
                table: "trips",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "change",
                table: "trips");

            migrationBuilder.DropColumn(
                name: "changes",
                table: "trips");

            migrationBuilder.DropColumn(
                name: "riders",
                table: "trips");
        }
    }
}
