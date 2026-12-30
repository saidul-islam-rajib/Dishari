using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Identity.Infrastructure.Persistence.Migrations
{
    public partial class Standing : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "changed_at",
                table: "vehicle_rules",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "standing",
                table: "rider_profiles",
                type: "jsonb",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "standing_at",
                table: "rider_profiles",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "version",
                table: "rider_profiles",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "standing",
                table: "people",
                type: "jsonb",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "version",
                table: "people",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "ix_rider_profiles_state_standing_at",
                table: "rider_profiles",
                columns: new[] { "state", "standing_at" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_rider_profiles_state_standing_at",
                table: "rider_profiles");

            migrationBuilder.DropColumn(
                name: "changed_at",
                table: "vehicle_rules");

            migrationBuilder.DropColumn(
                name: "standing",
                table: "rider_profiles");

            migrationBuilder.DropColumn(
                name: "standing_at",
                table: "rider_profiles");

            migrationBuilder.DropColumn(
                name: "version",
                table: "rider_profiles");

            migrationBuilder.DropColumn(
                name: "standing",
                table: "people");

            migrationBuilder.DropColumn(
                name: "version",
                table: "people");
        }
    }
}
