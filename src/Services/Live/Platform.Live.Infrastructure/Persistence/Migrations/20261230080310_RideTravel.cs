using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Live.Infrastructure.Persistence.Migrations
{
    public partial class RideTravel : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "seat",
                table: "ride_reports",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "vehicle",
                table: "ride_reports",
                type: "text",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "seat",
                table: "ride_reports");

            migrationBuilder.DropColumn(
                name: "vehicle",
                table: "ride_reports");
        }
    }
}
