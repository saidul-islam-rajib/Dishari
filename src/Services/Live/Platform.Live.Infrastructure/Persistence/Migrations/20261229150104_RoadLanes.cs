using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Live.Infrastructure.Persistence.Migrations
{
    public partial class RoadLanes : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "lanes",
                table: "road_lines",
                type: "jsonb",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "lanes",
                table: "road_lines");
        }
    }
}
