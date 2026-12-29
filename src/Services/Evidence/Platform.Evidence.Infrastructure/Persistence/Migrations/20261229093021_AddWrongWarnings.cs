using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Evidence.Infrastructure.Persistence.Migrations
{
    public partial class AddWrongWarnings : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "wrong_warnings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    rider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    hole_id = table.Column<Guid>(type: "uuid", nullable: false),
                    warned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_wrong_warnings", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_wrong_warnings_rider_id_hole_id",
                table: "wrong_warnings",
                columns: new[] { "rider_id", "hole_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_wrong_warnings_rider_id_sent_at",
                table: "wrong_warnings",
                columns: new[] { "rider_id", "sent_at" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "wrong_warnings");
        }
    }
}
