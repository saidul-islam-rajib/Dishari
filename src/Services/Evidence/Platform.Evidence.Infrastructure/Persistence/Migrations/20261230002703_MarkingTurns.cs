using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Evidence.Infrastructure.Persistence.Migrations
{
    public partial class MarkingTurns : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "held_until",
                table: "training_pictures",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "holder_id",
                table: "training_pictures",
                type: "uuid",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "held_until",
                table: "training_pictures");

            migrationBuilder.DropColumn(
                name: "holder_id",
                table: "training_pictures");
        }
    }
}
