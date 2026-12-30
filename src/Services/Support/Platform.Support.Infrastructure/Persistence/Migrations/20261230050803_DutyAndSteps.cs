using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Support.Infrastructure.Persistence.Migrations
{
    public partial class DutyAndSteps : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "closed_at",
                table: "emergency_alerts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_practice",
                table: "emergency_alerts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<byte[]>(
                name: "note_content",
                table: "emergency_alerts",
                type: "bytea",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "result",
                table: "emergency_alerts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "taken_at",
                table: "emergency_alerts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "taken_by",
                table: "emergency_alerts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "warned_at",
                table: "emergency_alerts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "warnings",
                table: "emergency_alerts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "alert_steps",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    alert_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    by = table.Column<Guid>(type: "uuid", nullable: true),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    contact_id = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_alert_steps", x => x.id);
                    table.ForeignKey(
                        name: "fk_alert_steps_emergency_alerts_alert_id",
                        column: x => x.alert_id,
                        principalTable: "emergency_alerts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "duty_members",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    number_content = table.Column<byte[]>(type: "bytea", nullable: true),
                    language = table.Column<string>(type: "text", nullable: false),
                    since = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_duty_members", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_emergency_alerts_state_closed_at",
                table: "emergency_alerts",
                columns: new[] { "state", "closed_at" });

            migrationBuilder.CreateIndex(
                name: "ix_alert_steps_alert_id_at",
                table: "alert_steps",
                columns: new[] { "alert_id", "at" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "alert_steps");

            migrationBuilder.DropTable(
                name: "duty_members");

            migrationBuilder.DropIndex(
                name: "ix_emergency_alerts_state_closed_at",
                table: "emergency_alerts");

            migrationBuilder.DropColumn(
                name: "closed_at",
                table: "emergency_alerts");

            migrationBuilder.DropColumn(
                name: "is_practice",
                table: "emergency_alerts");

            migrationBuilder.DropColumn(
                name: "note_content",
                table: "emergency_alerts");

            migrationBuilder.DropColumn(
                name: "result",
                table: "emergency_alerts");

            migrationBuilder.DropColumn(
                name: "taken_at",
                table: "emergency_alerts");

            migrationBuilder.DropColumn(
                name: "taken_by",
                table: "emergency_alerts");

            migrationBuilder.DropColumn(
                name: "warned_at",
                table: "emergency_alerts");

            migrationBuilder.DropColumn(
                name: "warnings",
                table: "emergency_alerts");
        }
    }
}
