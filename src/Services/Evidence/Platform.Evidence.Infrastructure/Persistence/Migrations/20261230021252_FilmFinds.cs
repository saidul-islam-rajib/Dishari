using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Evidence.Infrastructure.Persistence.Migrations
{
    public partial class FilmFinds : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "finds",
                table: "rides",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<Guid[]>(
                name: "looked_videos",
                table: "rides",
                type: "uuid[]",
                nullable: false,
                defaultValue: new Guid[0]);

            migrationBuilder.AddColumn<bool>(
                name: "alone",
                table: "reports",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "certainty",
                table: "reports",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "chance",
                table: "reports",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "model",
                table: "reports",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "width_metres",
                table: "reports",
                type: "double precision",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "finds",
                table: "rides");

            migrationBuilder.DropColumn(
                name: "looked_videos",
                table: "rides");

            migrationBuilder.DropColumn(
                name: "alone",
                table: "reports");

            migrationBuilder.DropColumn(
                name: "certainty",
                table: "reports");

            migrationBuilder.DropColumn(
                name: "chance",
                table: "reports");

            migrationBuilder.DropColumn(
                name: "model",
                table: "reports");

            migrationBuilder.DropColumn(
                name: "width_metres",
                table: "reports");
        }
    }
}
