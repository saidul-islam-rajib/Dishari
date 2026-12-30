using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Evidence.Infrastructure.Persistence.Migrations
{
    public partial class SuddenMoves : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "sudden_moves",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    rider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    place_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    hour = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sudden_moves", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "sudden_places",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    latitude = table.Column<double>(type: "double precision", nullable: false),
                    longitude = table.Column<double>(type: "double precision", nullable: false),
                    direction = table.Column<int>(type: "integer", nullable: true),
                    state = table.Column<string>(type: "text", nullable: false),
                    riders = table.Column<int>(type: "integer", nullable: false),
                    brakes = table.Column<int>(type: "integer", nullable: false),
                    swerves = table.Column<int>(type: "integer", nullable: false),
                    last_hour = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sudden_places", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_sudden_moves_place_id",
                table: "sudden_moves",
                column: "place_id");

            migrationBuilder.CreateIndex(
                name: "ix_sudden_moves_rider_id_sent_at",
                table: "sudden_moves",
                columns: new[] { "rider_id", "sent_at" });

            migrationBuilder.CreateIndex(
                name: "ix_sudden_moves_sent_at",
                table: "sudden_moves",
                column: "sent_at");

            migrationBuilder.CreateIndex(
                name: "ix_sudden_places_latitude_longitude",
                table: "sudden_places",
                columns: new[] { "latitude", "longitude" });

            migrationBuilder.CreateIndex(
                name: "ix_sudden_places_state_id",
                table: "sudden_places",
                columns: new[] { "state", "id" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sudden_moves");

            migrationBuilder.DropTable(
                name: "sudden_places");
        }
    }
}
