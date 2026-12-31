using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Rides.Infrastructure.Persistence.Migrations
{
    public partial class TripFilms : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "filmed_by",
                table: "trips",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "filmed_since",
                table: "trips",
                type: "timestamp with time zone",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "filmed_by",
                table: "trips");

            migrationBuilder.DropColumn(
                name: "filmed_since",
                table: "trips");
        }
    }
}
