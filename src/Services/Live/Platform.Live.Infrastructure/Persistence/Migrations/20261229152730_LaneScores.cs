using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Live.Infrastructure.Persistence.Migrations
{
    public partial class LaneScores : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "sure_right",
                table: "road_rides",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "sure_wrong",
                table: "road_rides",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "unsure_right",
                table: "road_rides",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "unsure_wrong",
                table: "road_rides",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "sure_right",
                table: "road_rides");

            migrationBuilder.DropColumn(
                name: "sure_wrong",
                table: "road_rides");

            migrationBuilder.DropColumn(
                name: "unsure_right",
                table: "road_rides");

            migrationBuilder.DropColumn(
                name: "unsure_wrong",
                table: "road_rides");
        }
    }
}
