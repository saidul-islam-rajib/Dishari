using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Evidence.Infrastructure.Persistence.Migrations
{
    public partial class StaffRides : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "video_id",
                table: "uploads",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "rides",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    collector_id = table.Column<Guid>(type: "uuid", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    video_ids = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                    parts = table.Column<string>(type: "jsonb", nullable: false),
                    points = table.Column<string>(type: "jsonb", nullable: false),
                    bumps = table.Column<string>(type: "jsonb", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_rides", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_rides_collector_id_sent_at",
                table: "rides",
                columns: new[] { "collector_id", "sent_at" });

            migrationBuilder.CreateIndex(
                name: "ix_rides_video_ids",
                table: "rides",
                column: "video_ids")
                .Annotation("Npgsql:IndexMethod", "gin");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "rides");

            migrationBuilder.DropColumn(
                name: "video_id",
                table: "uploads");
        }
    }
}
