using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Live.Infrastructure.Persistence.Migrations
{
    public partial class DangerLife : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "confirmed_at",
                table: "dangers",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ends_at",
                table: "dangers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "filled",
                table: "dangers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "ix_dangers_type_confirmed_at",
                table: "dangers",
                columns: new[] { "type", "confirmed_at" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_dangers_type_confirmed_at",
                table: "dangers");

            migrationBuilder.DropColumn(
                name: "confirmed_at",
                table: "dangers");

            migrationBuilder.DropColumn(
                name: "ends_at",
                table: "dangers");

            migrationBuilder.DropColumn(
                name: "filled",
                table: "dangers");
        }
    }
}
