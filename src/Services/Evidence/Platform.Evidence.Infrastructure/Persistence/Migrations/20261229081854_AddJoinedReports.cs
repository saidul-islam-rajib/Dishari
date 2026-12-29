using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Evidence.Infrastructure.Persistence.Migrations
{
    public partial class AddJoinedReports : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_reports_sent_at",
                table: "reports");

            migrationBuilder.AddColumn<int>(
                name: "joined",
                table: "reports",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "lead_id",
                table: "reports",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "seen_again_at",
                table: "reports",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "spot_latitude",
                table: "reports",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "spot_longitude",
                table: "reports",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<bool>(
                name: "gone",
                table: "known_holes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("UPDATE reports SET spot_latitude = latitude, spot_longitude = longitude");

            migrationBuilder.CreateIndex(
                name: "ix_reports_spot",
                table: "reports",
                columns: ["spot_latitude", "spot_longitude"],
                filter: "lead_id IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_reports_lead_id",
                table: "reports",
                column: "lead_id");

            migrationBuilder.CreateIndex(
                name: "ix_reports_sent_at",
                table: "reports",
                column: "sent_at",
                filter: "lead_id IS NULL AND (state = 'Waiting' OR needs_second_look)");

            migrationBuilder.AddForeignKey(
                name: "fk_reports_reports_lead_id",
                table: "reports",
                column: "lead_id",
                principalTable: "reports",
                principalColumn: "id");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_reports_reports_lead_id",
                table: "reports");

            migrationBuilder.DropIndex(
                name: "ix_reports_spot",
                table: "reports");

            migrationBuilder.DropIndex(
                name: "ix_reports_lead_id",
                table: "reports");

            migrationBuilder.DropIndex(
                name: "ix_reports_sent_at",
                table: "reports");

            migrationBuilder.DropColumn(
                name: "joined",
                table: "reports");

            migrationBuilder.DropColumn(
                name: "lead_id",
                table: "reports");

            migrationBuilder.DropColumn(
                name: "seen_again_at",
                table: "reports");

            migrationBuilder.DropColumn(
                name: "spot_latitude",
                table: "reports");

            migrationBuilder.DropColumn(
                name: "spot_longitude",
                table: "reports");

            migrationBuilder.DropColumn(
                name: "gone",
                table: "known_holes");

            migrationBuilder.CreateIndex(
                name: "ix_reports_sent_at",
                table: "reports",
                column: "sent_at",
                filter: "state = 'Waiting' OR needs_second_look");
        }
    }
}
