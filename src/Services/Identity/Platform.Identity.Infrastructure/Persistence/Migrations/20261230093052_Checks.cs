using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Identity.Infrastructure.Persistence.Migrations
{
    public partial class Checks : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "name_content",
                table: "rider_profiles");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "decided_at",
                table: "rider_profiles",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "decided_by",
                table: "rider_profiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "reason",
                table: "rider_profiles",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "sent_at",
                table: "rider_profiles",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "decided_at",
                table: "papers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "decided_by",
                table: "papers",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "held_number",
                table: "papers",
                type: "bytea",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "people",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name_content = table.Column<byte[]>(type: "bytea", nullable: false),
                    is_woman = table.Column<bool>(type: "boolean", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_people", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_papers_kind_held_number",
                table: "papers",
                columns: new[] { "kind", "held_number" },
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "people");

            migrationBuilder.DropIndex(
                name: "ix_papers_kind_held_number",
                table: "papers");

            migrationBuilder.DropColumn(
                name: "decided_at",
                table: "rider_profiles");

            migrationBuilder.DropColumn(
                name: "decided_by",
                table: "rider_profiles");

            migrationBuilder.DropColumn(
                name: "reason",
                table: "rider_profiles");

            migrationBuilder.DropColumn(
                name: "sent_at",
                table: "rider_profiles");

            migrationBuilder.DropColumn(
                name: "decided_at",
                table: "papers");

            migrationBuilder.DropColumn(
                name: "decided_by",
                table: "papers");

            migrationBuilder.DropColumn(
                name: "held_number",
                table: "papers");

            migrationBuilder.AddColumn<byte[]>(
                name: "name_content",
                table: "rider_profiles",
                type: "bytea",
                nullable: false,
                defaultValue: new byte[0]);
        }
    }
}
