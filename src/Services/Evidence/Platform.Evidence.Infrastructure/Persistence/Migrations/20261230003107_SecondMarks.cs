using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Evidence.Infrastructure.Persistence.Migrations
{
    public partial class SecondMarks : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "second_marker_id",
                table: "training_pictures",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "second_marking",
                table: "training_pictures",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "settled_by",
                table: "training_pictures",
                type: "uuid",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "second_marker_id",
                table: "training_pictures");

            migrationBuilder.DropColumn(
                name: "second_marking",
                table: "training_pictures");

            migrationBuilder.DropColumn(
                name: "settled_by",
                table: "training_pictures");
        }
    }
}
