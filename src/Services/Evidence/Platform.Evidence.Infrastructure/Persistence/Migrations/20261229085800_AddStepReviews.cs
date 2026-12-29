using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Evidence.Infrastructure.Persistence.Migrations
{
    public partial class AddStepReviews : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "asked_at",
                table: "misuse_steps",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "question",
                table: "misuse_steps",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "replied_at",
                table: "misuse_steps",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "replied_by",
                table: "misuse_steps",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "reply",
                table: "misuse_steps",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_misuse_steps_asked_at",
                table: "misuse_steps",
                column: "asked_at",
                filter: "replied_at IS NULL AND lifted_at IS NULL");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_misuse_steps_asked_at",
                table: "misuse_steps");

            migrationBuilder.DropColumn(
                name: "asked_at",
                table: "misuse_steps");

            migrationBuilder.DropColumn(
                name: "question",
                table: "misuse_steps");

            migrationBuilder.DropColumn(
                name: "replied_at",
                table: "misuse_steps");

            migrationBuilder.DropColumn(
                name: "replied_by",
                table: "misuse_steps");

            migrationBuilder.DropColumn(
                name: "reply",
                table: "misuse_steps");
        }
    }
}
