using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Identity.Infrastructure.Persistence.Migrations
{
    public partial class WorkPhotos : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_for_work",
                table: "paper_pictures",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "work_photos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    state = table.Column<string>(type: "text", nullable: false),
                    good_until = table.Column<DateOnly>(type: "date", nullable: false),
                    picture_id = table.Column<Guid>(type: "uuid", nullable: true),
                    note = table.Column<string>(type: "text", nullable: true),
                    agreed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    refusal = table.Column<string>(type: "text", nullable: true),
                    refusal_note = table.Column<string>(type: "text", nullable: true),
                    refused_in_a_row = table.Column<int>(type: "integer", nullable: false),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    decided_by = table.Column<Guid>(type: "uuid", nullable: true),
                    off_reason = table.Column<string>(type: "text", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_work_photos", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_work_photos_state_sent_at",
                table: "work_photos",
                columns: new[] { "state", "sent_at" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "work_photos");

            migrationBuilder.DropColumn(
                name: "is_for_work",
                table: "paper_pictures");
        }
    }
}
