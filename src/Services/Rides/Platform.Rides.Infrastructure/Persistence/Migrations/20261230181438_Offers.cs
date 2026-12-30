using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Rides.Infrastructure.Persistence.Migrations
{
    public partial class Offers : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "accepted_at",
                table: "trips",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "expected_at",
                table: "trips",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "hints",
                table: "trips",
                type: "jsonb",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "pickup_metres",
                table: "trips",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "rider_id",
                table: "trips",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "avoidances",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    other_id = table.Column<Guid>(type: "uuid", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_avoidances", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "offers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    trip_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    metres = table.Column<int>(type: "integer", nullable: false),
                    seconds = table.Column<int>(type: "integer", nullable: false),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    state = table.Column<string>(type: "text", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_offers", x => x.id);
                    table.ForeignKey(
                        name: "fk_offers_trips_trip_id",
                        column: x => x.trip_id,
                        principalTable: "trips",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "open_of_rider",
                table: "trips",
                column: "rider_id",
                unique: true,
                filter: "rider_id is not null and state in ('Accepted', 'Arrived', 'Riding')");

            migrationBuilder.CreateIndex(
                name: "searching",
                table: "trips",
                column: "booked_at",
                filter: "state = 'Searching'");

            migrationBuilder.CreateIndex(
                name: "ix_avoidances_account_id_other_id",
                table: "avoidances",
                columns: new[] { "account_id", "other_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_avoidances_other_id",
                table: "avoidances",
                column: "other_id");

            migrationBuilder.CreateIndex(
                name: "ix_offers_trip_id",
                table: "offers",
                column: "trip_id");

            migrationBuilder.CreateIndex(
                name: "waiting_of_rider",
                table: "offers",
                column: "rider_id",
                unique: true,
                filter: "state = 'Waiting'");

            migrationBuilder.CreateIndex(
                name: "waiting_of_trip",
                table: "offers",
                column: "trip_id",
                unique: true,
                filter: "state = 'Waiting'");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "avoidances");

            migrationBuilder.DropTable(
                name: "offers");

            migrationBuilder.DropIndex(
                name: "open_of_rider",
                table: "trips");

            migrationBuilder.DropIndex(
                name: "searching",
                table: "trips");

            migrationBuilder.DropColumn(
                name: "accepted_at",
                table: "trips");

            migrationBuilder.DropColumn(
                name: "expected_at",
                table: "trips");

            migrationBuilder.DropColumn(
                name: "hints",
                table: "trips");

            migrationBuilder.DropColumn(
                name: "pickup_metres",
                table: "trips");

            migrationBuilder.DropColumn(
                name: "rider_id",
                table: "trips");
        }
    }
}
