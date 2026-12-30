using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Rides.Infrastructure.Persistence.Migrations
{
    public partial class Cancelling : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "approach",
                table: "trips",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "cancel_answers",
                table: "trips",
                type: "jsonb",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "cancels",
                table: "trips",
                type: "jsonb",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "free_until",
                table: "trips",
                type: "timestamp with time zone",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "approach",
                table: "trips");

            migrationBuilder.DropColumn(
                name: "cancel_answers",
                table: "trips");

            migrationBuilder.DropColumn(
                name: "cancels",
                table: "trips");

            migrationBuilder.DropColumn(
                name: "free_until",
                table: "trips");
        }
    }
}
