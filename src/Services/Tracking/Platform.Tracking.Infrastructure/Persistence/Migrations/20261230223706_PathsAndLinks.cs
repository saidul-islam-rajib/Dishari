using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Tracking.Infrastructure.Persistence.Migrations
{
    public partial class PathsAndLinks : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "path_parts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    trip_id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    points = table.Column<string>(type: "jsonb", nullable: false),
                    saved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_path_parts", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "trip_shares",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    trip_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code_hash = table.Column<byte[]>(type: "bytea", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_trip_shares", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_path_parts_customer_id",
                table: "path_parts",
                column: "customer_id");

            migrationBuilder.CreateIndex(
                name: "ix_path_parts_rider_id",
                table: "path_parts",
                column: "rider_id");

            migrationBuilder.CreateIndex(
                name: "ix_path_parts_saved_at",
                table: "path_parts",
                column: "saved_at");

            migrationBuilder.CreateIndex(
                name: "ix_path_parts_trip_id",
                table: "path_parts",
                column: "trip_id");

            migrationBuilder.CreateIndex(
                name: "ix_trip_shares_account_id",
                table: "trip_shares",
                column: "account_id");

            migrationBuilder.CreateIndex(
                name: "ix_trip_shares_code_hash",
                table: "trip_shares",
                column: "code_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_trip_shares_trip_id_account_id",
                table: "trip_shares",
                columns: new[] { "trip_id", "account_id" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "path_parts");

            migrationBuilder.DropTable(
                name: "trip_shares");
        }
    }
}
