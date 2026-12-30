using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Rides.Infrastructure.Persistence.Migrations
{
    public partial class Fines : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "extras",
                table: "trips",
                type: "jsonb",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "cancel_records",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    trip_id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    by = table.Column<string>(type: "text", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: false),
                    cause = table.Column<string>(type: "text", nullable: false),
                    had_travelled = table.Column<bool>(type: "boolean", nullable: false),
                    fine_paisa = table.Column<long>(type: "bigint", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    counts_for = table.Column<Guid>(type: "uuid", nullable: true),
                    is_same_pair = table.Column<bool>(type: "boolean", nullable: false),
                    needs_look = table.Column<bool>(type: "boolean", nullable: false),
                    decision = table.Column<string>(type: "jsonb", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cancel_records", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "fine_credits",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fine_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: false),
                    paisa = table.Column<long>(type: "bigint", nullable: false),
                    is_advance = table.Column<bool>(type: "boolean", nullable: false),
                    given_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    state = table.Column<string>(type: "text", nullable: false),
                    carried_by = table.Column<Guid>(type: "uuid", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fine_credits", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "fines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    person = table.Column<string>(type: "text", nullable: false),
                    trip_id = table.Column<Guid>(type: "uuid", nullable: false),
                    paisa = table.Column<long>(type: "bigint", nullable: false),
                    gift = table.Column<string>(type: "jsonb", nullable: true),
                    given_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    state = table.Column<string>(type: "text", nullable: false),
                    carried_by = table.Column<Guid>(type: "uuid", nullable: true),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    question = table.Column<string>(type: "jsonb", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fines", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "pauses",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    given_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    times = table.Column<int>(type: "integer", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pauses", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_cancel_records_counts_for_at",
                table: "cancel_records",
                columns: new[] { "counts_for", "at" });

            migrationBuilder.CreateIndex(
                name: "ix_cancel_records_customer_id_rider_id",
                table: "cancel_records",
                columns: new[] { "customer_id", "rider_id" });

            migrationBuilder.CreateIndex(
                name: "to_look_at",
                table: "cancel_records",
                column: "at",
                filter: "needs_look");

            migrationBuilder.CreateIndex(
                name: "ix_fine_credits_account_id",
                table: "fine_credits",
                column: "account_id");

            migrationBuilder.CreateIndex(
                name: "ix_fine_credits_carried_by",
                table: "fine_credits",
                column: "carried_by");

            migrationBuilder.CreateIndex(
                name: "ix_fine_credits_fine_id_reason",
                table: "fine_credits",
                columns: new[] { "fine_id", "reason" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_fines_account_id",
                table: "fines",
                column: "account_id");

            migrationBuilder.CreateIndex(
                name: "ix_fines_carried_by",
                table: "fines",
                column: "carried_by");

            migrationBuilder.CreateIndex(
                name: "ix_pauses_until",
                table: "pauses",
                column: "until");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cancel_records");

            migrationBuilder.DropTable(
                name: "fine_credits");

            migrationBuilder.DropTable(
                name: "fines");

            migrationBuilder.DropTable(
                name: "pauses");

            migrationBuilder.DropColumn(
                name: "extras",
                table: "trips");
        }
    }
}
