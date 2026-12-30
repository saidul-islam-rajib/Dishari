using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Rides.Infrastructure.Persistence.Migrations
{
    public partial class Driving : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "arrived_at",
                table: "trips",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "customer_paid_at",
                table: "trips",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ending",
                table: "trips",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "new_codes",
                table: "trips",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "rematch_at",
                table: "trips",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "rider_got_cash_at",
                table: "trips",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "started_at",
                table: "trips",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "wrong_codes",
                table: "trips",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "street_codes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "text", nullable: false),
                    good_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_street_codes", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_trips_rider_id_accepted_at",
                table: "trips",
                columns: new[] { "rider_id", "accepted_at" });

            migrationBuilder.CreateIndex(
                name: "late",
                table: "trips",
                column: "rematch_at",
                filter: "state = 'Accepted'");

            migrationBuilder.CreateIndex(
                name: "unsettled",
                table: "trips",
                column: "rider_got_cash_at",
                filter: "state = 'Finished'");

            migrationBuilder.CreateIndex(
                name: "ix_street_codes_code",
                table: "street_codes",
                column: "code");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "street_codes");

            migrationBuilder.DropIndex(
                name: "ix_trips_rider_id_accepted_at",
                table: "trips");

            migrationBuilder.DropIndex(
                name: "late",
                table: "trips");

            migrationBuilder.DropIndex(
                name: "unsettled",
                table: "trips");

            migrationBuilder.DropColumn(
                name: "arrived_at",
                table: "trips");

            migrationBuilder.DropColumn(
                name: "customer_paid_at",
                table: "trips");

            migrationBuilder.DropColumn(
                name: "ending",
                table: "trips");

            migrationBuilder.DropColumn(
                name: "new_codes",
                table: "trips");

            migrationBuilder.DropColumn(
                name: "rematch_at",
                table: "trips");

            migrationBuilder.DropColumn(
                name: "rider_got_cash_at",
                table: "trips");

            migrationBuilder.DropColumn(
                name: "started_at",
                table: "trips");

            migrationBuilder.DropColumn(
                name: "wrong_codes",
                table: "trips");
        }
    }
}
