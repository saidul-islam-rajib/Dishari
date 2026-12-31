using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Support.Infrastructure.Persistence.Migrations
{
    public partial class RideComplaints : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "complaint",
                table: "tickets",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "decided_by",
                table: "tickets",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_second_look",
                table: "tickets",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_serious",
                table: "tickets",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "other_id",
                table: "tickets",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "trip_id",
                table: "tickets",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_tickets_other_id",
                table: "tickets",
                column: "other_id");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_tickets_other_id",
                table: "tickets");

            migrationBuilder.DropColumn(
                name: "complaint",
                table: "tickets");

            migrationBuilder.DropColumn(
                name: "decided_by",
                table: "tickets");

            migrationBuilder.DropColumn(
                name: "is_second_look",
                table: "tickets");

            migrationBuilder.DropColumn(
                name: "is_serious",
                table: "tickets");

            migrationBuilder.DropColumn(
                name: "other_id",
                table: "tickets");

            migrationBuilder.DropColumn(
                name: "trip_id",
                table: "tickets");
        }
    }
}
