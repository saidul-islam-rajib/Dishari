using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Identity.Infrastructure.Persistence.Migrations
{
    public partial class Lesson : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "lesson_passed_at",
                table: "rider_profiles",
                type: "timestamp with time zone",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "lesson_passed_at",
                table: "rider_profiles");
        }
    }
}
