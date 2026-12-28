using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Accounts.Infrastructure.Persistence.Migrations
{
    public partial class SendCodesSeveralWays : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "channel",
                table: "code_requests",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "language",
                table: "code_requests",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "sent_at",
                table: "code_requests",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<int>(
                name: "times_sent",
                table: "code_requests",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "channel",
                table: "code_requests");

            migrationBuilder.DropColumn(
                name: "language",
                table: "code_requests");

            migrationBuilder.DropColumn(
                name: "sent_at",
                table: "code_requests");

            migrationBuilder.DropColumn(
                name: "times_sent",
                table: "code_requests");
        }
    }
}
