using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Live.Infrastructure.Persistence.Migrations
{
    public partial class RideSpeeds : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "late_drop",
                table: "ride_reports",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "late_drop_squares",
                table: "ride_reports",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<int>(
                name: "late_passes",
                table: "ride_reports",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<double>(
                name: "late_speed",
                table: "ride_reports",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<string>(
                name: "phone",
                table: "ride_reports",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "silent_drop",
                table: "ride_reports",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "silent_drop_squares",
                table: "ride_reports",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<int>(
                name: "silent_passes",
                table: "ride_reports",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<double>(
                name: "silent_speed",
                table: "ride_reports",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "warned_drop",
                table: "ride_reports",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "warned_drop_squares",
                table: "ride_reports",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<int>(
                name: "warned_passes",
                table: "ride_reports",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<double>(
                name: "warned_speed",
                table: "ride_reports",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "late_drop",
                table: "ride_reports");

            migrationBuilder.DropColumn(
                name: "late_drop_squares",
                table: "ride_reports");

            migrationBuilder.DropColumn(
                name: "late_passes",
                table: "ride_reports");

            migrationBuilder.DropColumn(
                name: "late_speed",
                table: "ride_reports");

            migrationBuilder.DropColumn(
                name: "phone",
                table: "ride_reports");

            migrationBuilder.DropColumn(
                name: "silent_drop",
                table: "ride_reports");

            migrationBuilder.DropColumn(
                name: "silent_drop_squares",
                table: "ride_reports");

            migrationBuilder.DropColumn(
                name: "silent_passes",
                table: "ride_reports");

            migrationBuilder.DropColumn(
                name: "silent_speed",
                table: "ride_reports");

            migrationBuilder.DropColumn(
                name: "warned_drop",
                table: "ride_reports");

            migrationBuilder.DropColumn(
                name: "warned_drop_squares",
                table: "ride_reports");

            migrationBuilder.DropColumn(
                name: "warned_passes",
                table: "ride_reports");

            migrationBuilder.DropColumn(
                name: "warned_speed",
                table: "ride_reports");
        }
    }
}
